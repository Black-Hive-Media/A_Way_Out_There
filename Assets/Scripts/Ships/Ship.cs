using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A ship in the world. Owns its ShipState (credits, fuel, hull, cargo) and is the only way
/// to change it. HUD and port scripts bind to a Ship and listen to its events.
/// Goes on the root of the player ship (PlayerShip in GameScene).
/// </summary>
[DisallowMultipleComponent]
public class Ship : MonoBehaviour, ITradeParty
{
    [Header("Identity")]
    [SerializeField] private string shipId = "ship_1";
    [SerializeField] private string shipName = "Ship 1";
    [Tooltip("The ship's hull: base hold and starting parts (laser, tractor, thrusters).")]
    [SerializeField, Required] private ShipHullDefinition hull;

    [Header("Wiring")]
    [Tooltip("The scene's GameSession (sim clock, current system, autosave).")]
    [SerializeField, Required] private GameSession session;
    [Tooltip("The ship AI that talks to this ship's crew.")]
    [SerializeField, Required] private AI_Manager ai;
    [Tooltip("This ship's slot: camera, follow camera, HUD and dock menu (step 11a).")]
    [SerializeField, Required] private ShipRig rig;
    [Tooltip("This ship's mining laser (the HardPoints child).")]
    [SerializeField, Required] private LaserController laser;
    [Tooltip("This ship's tractor beam (the TractorBeam child).")]
    [SerializeField, Required] private TractorBeam tractor;

    [Header("Starting values")]
    [Tooltip("Credits the crew starts with.")]
    [SerializeField, Min(0)] private int startingCredits = 40;
    [SerializeField, Min(0)] private float startingFuel = 100f;

    private ShipState state;
    // Same-object components, cached on first use
    private PlayerMovement movement;
    private ShipSystemsManager systems;
    private UnityEngine.InputSystem.PlayerInput input;
    private Rigidbody2D body;
    private SpriteRenderer hullRenderer;
    private bool startingPartsInstalled;

    /// <summary>Installed upgrade per slot: the content asset and its save record.</summary>
    private readonly Dictionary<UpgradeSlot, (UpgradeDefinition upgrade, InstalledUpgrade record)> installed =
        new Dictionary<UpgradeSlot, (UpgradeDefinition, InstalledUpgrade)>();

    /// <summary>(new balance, change). Change is negative when spending.</summary>
    public event Action<int, int> CreditsChanged;
    /// <summary>Fuel changed (a jump, a refill); the argument is the new amount.</summary>
    public event Action<float> FuelChanged;
    /// <summary>An item instance came aboard.</summary>
    public event Action<ItemInstance> CargoAdded;
    /// <summary>An item instance left the ship (sold, jettisoned...).</summary>
    public event Action<ItemInstance> CargoRemoved;
    /// <summary>An item did not fit; it was not added.</summary>
    public event Action<ItemInstance> CargoRejected;
    /// <summary>(new cargo_units_max).</summary>
    public event Action<int> CargoCapacityChanged;
    /// <summary>A cargo item went off and is now its perished item (same instanceId).</summary>
    public event Action<ItemInstance> CargoPerished;
    /// <summary>The whole state was replaced (load or new game); views should redraw everything.</summary>
    public event Action StateReplaced;
    /// <summary>A part was installed (slot); stats are already applied.</summary>
    public event Action<UpgradeSlot> UpgradeInstalled;
    /// <summary>Hull or part condition changed (wear or repair); stats are already applied.</summary>
    public event Action ConditionChanged;
    /// <summary>The ship took wear; the argument is the lowest warning level passed (0.25, 0.5) or 0.</summary>
    public event Action<float> Worn;
    /// <summary>A different engine trail was fitted (step 15d).</summary>
    public event Action TrailChanged;

    public ShipState State
    {
        get
        {
            EnsureState();
            return state;
        }
    }

    public string Id => State.id;
    /// <summary>The ship's name as crews see it ("Ship 1").</summary>
    public string DisplayName => string.IsNullOrEmpty(State.name) ? shipName : State.name;
    public int Credits => State.credits;
    public int CargoUnitsUsed => State.CargoUnitsUsed;
    public int CargoUnitsMax => State.cargoUnitsMax;
    public bool IsCargoFull => State.IsCargoFull;
    public IReadOnlyList<ItemInstance> Cargo => State.cargo;
    public int CargoUnitsFree => State.CargoUnitsFree;
    public Vector2 Position => transform.position;
    /// <summary>The solar system the ship is in now (step 16b), from where it is in the scene.</summary>
    public SolarSystemDefinition StarSystem => session != null ? session.SystemAt(Position) : null;
    public string SystemId => StarSystem != null ? StarSystem.Id : "";
    public bool IsNpc => false;

    /// <summary>The system picked on the galaxy map as where the crew is headed; empty for none.</summary>
    public string MapDestinationId
    {
        get => State.mapDestinationSystemId ?? "";
        set => State.mapDestinationSystemId = value ?? "";
    }

    public ShipHullDefinition Hull => hull;
    public int BaseCargoUnits => hull != null ? hull.baseCargoUnits : 0;
    public GameSession Session => session;
    public ShipRig Rig => rig;
    /// <summary>True while a Co-pilot runs this ship's laser and tractor beam (step 11b).</summary>
    /// <summary>True while the Pilot has the flight controls (not docked, not in a menu).</summary>
    public bool IsFlying => Input != null && Input.currentActionMap != null && Input.currentActionMap.name == "Player";
    public bool HasCoPilot => rig != null && rig.CoPilot != null && rig.CoPilot.Seated;

    /// <summary>The installed Cargo upgrade, or null for the base hold.</summary>
    public UpgradeDefinition CargoUpgrade => GetInstalled(UpgradeSlot.Cargo);

    /// <summary>The upgrade installed in a slot, or null.</summary>
    public UpgradeDefinition GetInstalled(UpgradeSlot slot)
    {
        EnsureStartingParts();
        return installed.TryGetValue(slot, out var entry) ? entry.upgrade : null;
    }

    /// <summary>The save record (condition, trade-in basis...) of the part in a slot, or null.</summary>
    public InstalledUpgrade GetInstalledRecord(UpgradeSlot slot)
    {
        EnsureStartingParts();
        return installed.TryGetValue(slot, out var entry) ? entry.record : null;
    }

    /// <summary>Save records for every installed upgrade (InstalledUpgrade rows).</summary>
    public List<InstalledUpgrade> InstalledUpgrades
    {
        get
        {
            EnsureStartingParts();
            var list = new List<InstalledUpgrade>();
            foreach (var entry in installed.Values)
                list.Add(entry.record);
            list.Sort((a, b) => a.slot.CompareTo(b.slot));
            return list;
        }
    }

    /// <summary>This ship's mining laser (Inspector).</summary>
    public LaserController Laser => laser;
    /// <summary>This ship's tractor beam (Inspector).</summary>
    public TractorBeam Tractor => tractor;
    /// <summary>Thrusters, on this same object.</summary>
    public PlayerMovement Movement => movement != null ? movement : movement = GetComponent<PlayerMovement>();
    /// <summary>Laser and tractor switching, on this same object.</summary>
    public ShipSystemsManager Systems => systems != null ? systems : systems = GetComponent<ShipSystemsManager>();
    /// <summary>The crew's input, on this same object.</summary>
    public UnityEngine.InputSystem.PlayerInput Input => input != null ? input : input = GetComponent<UnityEngine.InputSystem.PlayerInput>();
    public Rigidbody2D Body => body != null ? body : body = GetComponent<Rigidbody2D>();
    /// <summary>The hull sprite, on this same object (ports draw it behind the doors while docked).</summary>
    public SpriteRenderer HullRenderer => hullRenderer != null ? hullRenderer : hullRenderer = GetComponent<SpriteRenderer>();

    private void Awake()
    {
        if (!Wiring.Check(this))
            return;
        EnsureState();
        EnsureStartingParts();
    }

    /// <summary>The crew's Ship AI tone setting. HailMenu loads it from the player's settings and changes it.</summary>
    public ShipAiTone Tone { get; set; } = ShipAiTone.Mixed;

    /// <summary>The ship AI says its line for this trigger (DialogTriggers) to this crew.</summary>
    public void Say(string trigger, params (string key, string value)[] tokens)
    {
        if (CanHear)
            Hear(Ask(SpeakerKind.ShipAI), "Ship AI", trigger, tokens);
    }

    /// <summary>False for a ship with no comms panel or session (tests, unwired prefabs): it stays quiet.</summary>
    private bool CanHear => ai != null && session != null && session.Dialog != null;

    /// <summary>A dialog request heard by this crew, here and now, in its tone.</summary>
    public DialogAsk Ask(SpeakerKind speaker, string speakerKey = "", string portId = "") => new DialogAsk
    {
        speaker = speaker,
        speakerKey = speakerKey ?? "",
        systemId = SystemId,
        portId = portId ?? "",
        tone = Tone,
        listenerId = Id,
    };

    /// <summary>
    /// Someone speaks to this crew: their dialog line for the trigger, with {ship}, {credits} and
    /// {system} filled in besides the tokens given. False if there's no line or comms is hidden.
    /// </summary>
    public bool Hear(DialogAsk ask, string speakerName, string trigger, params (string key, string value)[] tokens)
    {
        if (!CanHear)
            return false;
        var all = new List<(string key, string value)>(tokens ?? System.Array.Empty<(string, string)>())
        {
            ("ship", DisplayName),
            ("credits", Credits.ToString("N0")),
            ("system", StarSystem != null ? StarSystem.displayName : ""),
        };
        DialogLine line = session.Dialog.Line(trigger, ask, all.ToArray());
        return !line.IsEmpty && ai.Post(speakerName, line.text, line.channel);
    }

    /// <summary>Anyone speaks on this crew's comms with text already chosen. False if comms is hidden right now.</summary>
    public bool Post(string speaker, string text, DialogChannel channel = DialogChannel.ShipAI) =>
        ai != null && ai.Post(speaker, text, channel);

    /// <summary>A fresh ship gets its hull's parts the first time anything asks about them.</summary>
    private void EnsureStartingParts()
    {
        if (startingPartsInstalled)
            return;
        startingPartsInstalled = true;
        InstallStartingParts(onlyEmptySlots: true);
    }

    private void EnsureState()
    {
        if (state != null)
            return;
        state = NewStartingState();
    }

    private ShipState NewStartingState() => new ShipState
    {
        id = shipId,
        hullId = hull != null ? hull.Id : "",
        name = shipName,
        credits = startingCredits,
        fuel = startingFuel,
        hullCondition = 1f,
        cargoUnitsMax = BaseCargoUnits,
    };

    // ---------------------------------------------------------------- Credits

    public void AddCredits(int amount)
    {
        if (amount <= 0)
            return;
        State.credits += amount;
        CreditsChanged?.Invoke(state.credits, amount);
    }

    /// <summary>Spends the credits if the wallet has enough. Returns false (and spends nothing) otherwise.</summary>
    public bool TrySpendCredits(int cost)
    {
        if (cost < 0 || State.credits < cost)
            return false;
        state.credits -= cost;
        CreditsChanged?.Invoke(state.credits, -cost);
        return true;
    }

    // ---------------------------------------------------------------- Fuel and jumps (step 16b)

    public float Fuel => State.fuel;
    /// <summary>The tank: the hull's base fuel (FuelTank parts come later).</summary>
    public float FuelMax => hull != null ? hull.baseFuel : startingFuel;

    /// <summary>How far one jump goes: the Hyperdrive's jump_range (0 without one).</summary>
    public float JumpRange
    {
        get
        {
            UpgradeDefinition part = GetInstalled(UpgradeSlot.Hyperdrive);
            InstalledUpgrade record = GetInstalledRecord(UpgradeSlot.Hyperdrive);
            return part != null ? part.EffectiveStat(StatKeys.JumpRange, record != null ? record.condition : 1f, 0f) : 0f;
        }
    }

    /// <summary>Uses fuel if the tank has enough. Returns false (and uses nothing) otherwise.</summary>
    public bool TrySpendFuel(float amount)
    {
        if (amount < 0f || State.fuel + 0.0001f < amount)
            return false;
        state.fuel = Mathf.Max(0f, state.fuel - amount);
        FuelChanged?.Invoke(state.fuel);
        return true;
    }

    /// <summary>Adds fuel up to a full tank. Returns how much went in.</summary>
    public float AddFuel(float amount)
    {
        float added = Mathf.Clamp(amount, 0f, Mathf.Max(0f, FuelMax - State.fuel));
        if (added <= 0f)
            return 0f;
        state.fuel += added;
        FuelChanged?.Invoke(state.fuel);
        return added;
    }

    // ---------------------------------------------------------------- Cargo

    public bool CanFit(ItemInstance item) =>
        item != null && State.CargoUnitsUsed + item.CargoUnits <= state.cargoUnitsMax;

    public bool CanFit(CollectibleItem item) =>
        item != null && State.CargoUnitsUsed + item.cargoUnitsRequired <= state.cargoUnitsMax;

    /// <summary>
    /// Puts the instance aboard if it fits and isn't already aboard; sets its shipId.
    /// Raises CargoAdded, or CargoRejected if it doesn't fit.
    /// </summary>
    public bool AddCargo(ItemInstance item)
    {
        if (item == null || State.FindCargo(item.instanceId) != null)
            return false;
        if (!CanFit(item))
        {
            CargoRejected?.Invoke(item);
            return false;
        }
        item.shipId = state.id;
        state.cargo.Add(item);
        CargoAdded?.Invoke(item);
        return true;
    }

    /// <summary>
    /// Convenience: makes a new instance of a content item (current system, current sim time)
    /// and puts it aboard. Returns the instance, or null if it didn't fit.
    /// </summary>
    public ItemInstance AddCargo(CollectibleItem item, AcquisitionSource source)
    {
        if (item == null)
            return null;
        ItemInstance instance = ItemInstance.Create(item, source,
            SystemId, session != null ? session.Clock.Now : 0);
        return AddCargo(instance) ? instance : null;
    }

    /// <summary>Takes the instance with this id off the ship and returns it, or null if it isn't aboard.</summary>
    public ItemInstance RemoveCargo(string instanceId)
    {
        ItemInstance item = State.FindCargo(instanceId);
        if (item == null)
            return null;
        state.cargo.Remove(item);
        item.shipId = "";
        CargoRemoved?.Invoke(item);
        return item;
    }

    public ItemInstance FindCargo(string instanceId) => State.FindCargo(instanceId);

    /// <summary>
    /// Turns cargo whose perish time has passed into its perished item (same instance, new item).
    /// Raises CargoPerished for each. Returns the items that perished.
    /// </summary>
    public List<ItemInstance> ExpirePerished(double now, ContentDatabase content)
    {
        var perished = new List<ItemInstance>();
        foreach (ItemInstance item in State.cargo)
        {
            if (item == null || !item.HasPerished(now))
                continue;
            CollectibleItem definition = item.Resolve(content);
            if (definition == null || definition.perishedItem == null)
            {
                item.perishAt = ItemInstance.NoPerish; // nothing to become: it just stops perishing
                continue;
            }
            item.BecomePerished(definition.perishedItem);
            perished.Add(item);
        }
        foreach (ItemInstance item in perished)
            CargoPerished?.Invoke(item);
        return perished;
    }

    // ---------------------------------------------------------------- Upgrades

    /// <summary>
    /// Installs a part into its slot, replacing what was there, and applies its stats (cargo
    /// capacity, laser, tractor, thrusters). Returns the record of the part it replaced, or null.
    /// announce = false skips the AI line and HUD events (loading, new game).
    /// restoreRecord keeps a loaded InstalledUpgrade row instead of making a new one.
    /// </summary>
    public InstalledUpgrade InstallUpgrade(UpgradeDefinition upgrade, PartSource source, int tradeInBasis,
        bool announce = true, InstalledUpgrade restoreRecord = null)
    {
        if (upgrade == null)
            return null;
        startingPartsInstalled = true; // an explicit install wins over the hull's defaults

        UpgradeSlot slot = upgrade.slot;
        InstalledUpgrade previous = installed.TryGetValue(slot, out var old) ? old.record : null;

        InstalledUpgrade record = restoreRecord ?? new InstalledUpgrade
        {
            condition = 1f,
            tradeInBasis = Mathf.Max(0, tradeInBasis),
            source = source,
            installedAt = session != null ? session.Clock.Now : 0,
        };
        record.shipId = State.id;
        record.slot = slot;
        record.upgradeId = upgrade.Id;
        record.condition = Mathf.Clamp01(record.condition);
        installed[slot] = (upgrade, record);

        ApplySlot(slot, announce);
        if (announce)
        {
            if (slot == UpgradeSlot.MiningLaser)
                Say(DialogTriggers.LaserUpgraded);
            UpgradeInstalled?.Invoke(slot);
        }
        return previous;
    }

    /// <summary>Re-applies every slot's stats (after a load, or condition changes in step 9).</summary>
    public void ApplyAllSlots()
    {
        foreach (UpgradeSlot slot in (UpgradeSlot[])Enum.GetValues(typeof(UpgradeSlot)))
            ApplySlot(slot, announce: false);
    }

    /// <summary>Pushes the slot's part (or none) to whatever it drives.</summary>
    private void ApplySlot(UpgradeSlot slot, bool announce)
    {
        UpgradeDefinition part = null;
        float condition = 1f;
        if (installed.TryGetValue(slot, out var entry))
        {
            part = entry.upgrade;
            condition = entry.record != null ? entry.record.condition : 1f;
        }

        switch (slot)
        {
            case UpgradeSlot.Cargo:
                int extra = part != null ? Mathf.RoundToInt(part.EffectiveStat(StatKeys.CargoUnits, condition, 0f)) : 0;
                State.cargoUnitsMax = BaseCargoUnits + Mathf.Max(0, extra);
                if (announce)
                    CargoCapacityChanged?.Invoke(state.cargoUnitsMax);
                break;
            case UpgradeSlot.MiningLaser:
                if (Laser != null)
                    Laser.ApplyPart(part, condition);
                break;
            case UpgradeSlot.Tractor:
                if (Tractor != null)
                    Tractor.ApplyPart(part, condition);
                break;
            case UpgradeSlot.Thrusters:
                if (Movement != null)
                    Movement.ApplyPart(part, condition, HullFactor);
                break;
            // Hyperdrive, FuelTank and Cosmetic have nothing to drive yet (step 16 and later).
        }
    }

    // ---------------------------------------------------------------- Condition and wear

    /// <summary>Slots a collision can wear (never the Cargo hold: a worn hold would change nothing).</summary>
    public static readonly UpgradeSlot[] WearableSlots = { UpgradeSlot.MiningLaser, UpgradeSlot.Tractor, UpgradeSlot.Thrusters };

    private readonly System.Random wearRandom = new System.Random();

    public float HullCondition => State.hullCondition;

    /// <summary>Top-speed factor from hull condition: floor + (1 − floor) × condition.</summary>
    public float HullFactor => UpgradeMath.Effective(1f, hull != null ? hull.performanceFloor : 1f, State.hullCondition, false);

    /// <summary>Sets hull condition (0..1) and re-applies stats. No AI line (repairs, loading, tests).</summary>
    public void SetHullCondition(float condition)
    {
        State.hullCondition = Mathf.Clamp01(condition);
        ApplyAllSlots();
        ConditionChanged?.Invoke();
    }

    /// <summary>Sets an installed part's condition (0..1) and re-applies stats. False if the slot is empty.</summary>
    public bool SetPartCondition(UpgradeSlot slot, float condition)
    {
        InstalledUpgrade record = GetInstalledRecord(slot);
        if (record == null)
            return false;
        record.condition = Mathf.Clamp01(condition);
        ApplyAllSlots();
        ConditionChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// The ship takes a mishap's wear (from wear_rules.csv, found by source). impactSpeed matters
    /// for collision rules; overheating uses 1 event. The ship AI warns when the hull or a part drops
    /// through 50% or 25%.
    /// </summary>
    public void TakeWear(WearRuleDefinition.Source source, float impactSpeed = 0f)
    {
        WearRuleDefinition rule = null;
        if (session != null && session.Content != null)
            foreach (WearRuleDefinition r in session.Content.All<WearRuleDefinition>())
                if (r.source == source)
                {
                    rule = r;
                    break;
                }
        if (rule != null)
            TakeWear(rule, rule.ScaleFor(impactSpeed));
    }

    /// <summary>Applies a wear rule scaled by scale (units of wear). Returns the slot whose part was worn, or null.</summary>
    public UpgradeSlot? TakeWear(WearRuleDefinition rule, float scale)
    {
        if (rule == null || scale <= 0f)
            return null;

        float crossed = 0f;
        float hullLoss = rule.hullWear / 100f * scale;
        if (hullLoss > 0f)
        {
            float before = State.hullCondition;
            State.hullCondition = Mathf.Clamp01(before - hullLoss);
            crossed = Lowest(crossed, WarnIfCrossed(before, State.hullCondition, DialogTriggers.HullWorn50, DialogTriggers.HullWorn25));
        }

        UpgradeSlot? worn = null;
        if (rule.partWear > 0f)
        {
            worn = rule.partTarget == WearRuleDefinition.PartTarget.Slot ? rule.slot
                : rule.partTarget == WearRuleDefinition.PartTarget.RandomPart ? PickWearablePart()
                : (UpgradeSlot?)null;
            InstalledUpgrade record = worn.HasValue ? GetInstalledRecord(worn.Value) : null;
            UpgradeDefinition part = worn.HasValue ? GetInstalled(worn.Value) : null;
            if (record != null && part != null)
            {
                float loss = rule.partWear / 100f * scale * (1f - Mathf.Clamp01(part.damageResistance));
                float before = record.condition;
                record.condition = Mathf.Clamp01(before - loss);
                crossed = Lowest(crossed, WarnIfCrossed(before, record.condition, DialogTriggers.PartWorn50, DialogTriggers.PartWorn25));
            }
            else
                worn = null;
        }

        ApplyAllSlots();
        ConditionChanged?.Invoke();
        Worn?.Invoke(crossed);
        return worn;
    }

    private static float Lowest(float a, float b) => a == 0f ? b : b == 0f ? a : Mathf.Min(a, b);

    private UpgradeSlot? PickWearablePart()
    {
        var installedSlots = new List<UpgradeSlot>();
        foreach (UpgradeSlot slot in WearableSlots)
            if (GetInstalled(slot) != null)
                installedSlots.Add(slot);
        return installedSlots.Count > 0 ? installedSlots[wearRandom.Next(installedSlots.Count)] : (UpgradeSlot?)null;
    }

    /// <summary>The lowest warning level a drop from before to after passed through (0.25 or 0.5), or 0.</summary>
    public static float CrossedWarning(float before, float after)
    {
        if (before > 0.25f && after <= 0.25f)
            return 0.25f;
        if (before > 0.5f && after <= 0.5f)
            return 0.5f;
        return 0f;
    }

    private float WarnIfCrossed(float before, float after, string at50, string at25)
    {
        float crossed = CrossedWarning(before, after);
        if (crossed == 0.25f)
            Say(at25);
        else if (crossed == 0.5f)
            Say(at50);
        return crossed;
    }

    /// <summary>Bumps wear the ship: asteroids and floating debris, above their minimum speed. Other ships never do.</summary>
    private void OnCollisionEnter2D(Collision2D collision)
    {
        Rigidbody2D other = collision.rigidbody;
        if (other == null)
            return;
        float speed = collision.relativeVelocity.magnitude;
        if (other.TryGetComponent(out AsteroidHandler _))
            TakeWear(WearRuleDefinition.Source.AsteroidBump, speed);
        else if (other.TryGetComponent(out ItemWorldDisplay item) && (tractor == null || !tractor.IsHolding(item)))
            TakeWear(WearRuleDefinition.Source.DebrisImpact, speed);
    }

    /// <summary>Installs the hull's starting parts (into empty slots only, or into every slot they cover).</summary>
    private void InstallStartingParts(bool onlyEmptySlots)
    {
        startingPartsInstalled = true;
        if (hull == null || hull.startingParts == null)
            return;
        foreach (UpgradeDefinition part in hull.startingParts)
        {
            if (part == null || (onlyEmptySlots && installed.ContainsKey(part.slot)))
                continue;
            InstallUpgrade(part, PartSource.Starting, part.cost, announce: false);
        }
    }

    // ---------------------------------------------------------------- Save / load

    /// <summary>This ship as a save record: its state, where it is, and its installed upgrades.</summary>
    public ShipSave CaptureSave(string systemId)
    {
        var rb = GetComponent<Rigidbody2D>();
        Vector2 position = rb != null ? rb.position : (Vector2)transform.position;
        float rotation = rb != null ? rb.rotation : transform.eulerAngles.z;
        return new ShipSave
        {
            state = State,
            systemId = systemId ?? "",
            position = new SavedVector2(position.x, position.y),
            rotation = rotation,
            upgrades = InstalledUpgrades,
        };
    }

    /// <summary>
    /// Replaces this ship's state with a loaded one. Cargo and upgrade ids are resolved through the
    /// content database; unknown ids are logged and skipped. Upgrades are re-applied through
    /// InstallUpgrade so stats match a ship that bought them.
    /// </summary>
    public void RestoreSave(ShipSave save, ContentDatabase content)
    {
        ShipState saved = save != null && save.state != null ? save.state : NewStartingState();

        ResetUpgrades();
        state = new ShipState
        {
            id = shipId, // the scene ship keeps its id
            hullId = !string.IsNullOrEmpty(saved.hullId) ? saved.hullId : hull != null ? hull.Id : "",
            name = shipName, // crews can't rename ships yet, so the scene name wins (older saves said "Ship 1" for every ship)
            credits = Mathf.Max(0, saved.credits),
            fuel = saved.fuel,
            hullCondition = Mathf.Clamp01(saved.hullCondition),
            cargoUnitsMax = BaseCargoUnits,
            cargo = SaveRestore.ResolveCargo(saved.cargo, content, shipId),
            trailId = saved.trailId ?? "",
            cosmeticIds = saved.cosmeticIds ?? new List<string>(),
            badges = saved.badges ?? new List<Badge>(),
        };

        if (save != null && save.upgrades != null)
        {
            foreach (InstalledUpgrade record in save.upgrades)
            {
                if (record == null)
                    continue;
                UpgradeDefinition upgrade = SaveRestore.ResolveUpgrade(record.upgradeId, content, shipId);
                if (upgrade != null)
                    InstallUpgrade(upgrade, record.source, record.tradeInBasis, announce: false, restoreRecord: record);
            }
        }
        InstallStartingParts(onlyEmptySlots: true); // saves from before step 8 had no starting parts
        ApplyAllSlots();

        if (save != null)
            PlaceAt(new Vector2(save.position.x, save.position.y), save.rotation);

        StateReplaced?.Invoke();
    }

    /// <summary>Fits an engine trail the crew owns (empty = the standard flame). False if they haven't unlocked it.</summary>
    public bool FitTrail(string cosmeticId)
    {
        cosmeticId ??= "";
        if (!CrewRewards.Owns(State, cosmeticId))
            return false;
        if (State.trailId != cosmeticId)
        {
            State.trailId = cosmeticId;
            TrailChanged?.Invoke();
        }
        return true;
    }

    /// <summary>Back to the Inspector's starting values (new game). Position is left as it is.</summary>
    public void ResetToStart()
    {
        ResetUpgrades();
        state = NewStartingState();
        InstallStartingParts(onlyEmptySlots: false);
        ApplyAllSlots();
        StateReplaced?.Invoke();
    }

    private void ResetUpgrades()
    {
        installed.Clear();
        startingPartsInstalled = true; // the caller decides what goes back in
    }

    private void PlaceAt(Vector2 position, float rotation)
    {
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.position = position;
            rb.rotation = rotation;
        }
        transform.SetPositionAndRotation(new Vector3(position.x, position.y, 0f), Quaternion.Euler(0f, 0f, rotation));
    }
}
