using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A ship in the world. Owns its ShipState (credits, fuel, hull, cargo) and is the only way
/// to change it. HUD and port scripts bind to a Ship and listen to its events.
/// Goes on the root of the player ship (PlayerShip in GameScene).
/// </summary>
[DisallowMultipleComponent]
public class Ship : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string shipId = "ship_1";
    [SerializeField] private string shipName = "Ship 1";
    [Tooltip("The ship's hull: base hold and starting parts (laser, tractor, thrusters).")]
    [SerializeField] private ShipHullDefinition hull;
    [Tooltip("Old: hull id from before hull assets. Used only when Hull is empty; removed once the step 8 migration is confirmed.")]
    [SerializeField] private string hullId = "";

    [Header("Starting values")]
    [Tooltip("Credits the crew starts with. Replaces the PlayerWallet asset at runtime.")]
    [SerializeField, Min(0)] private int startingCredits = 40;
    [SerializeField, Min(0)] private float startingFuel = 100f;

    [Header("Cargo")]
    [Tooltip("Cargo units before any Cargo upgrade, when no Hull is set (the hull's base hold wins).")]
    [SerializeField, Min(0)] private int baseCargoUnits = 3;

    private ShipState state;
    private LaserController laser;
    private TractorBeam tractor;
    private PlayerMovement movement;
    private bool startingPartsInstalled;

    /// <summary>Installed upgrade per slot: the content asset and its save record.</summary>
    private readonly Dictionary<UpgradeSlot, (UpgradeDefinition upgrade, InstalledUpgrade record)> installed =
        new Dictionary<UpgradeSlot, (UpgradeDefinition, InstalledUpgrade)>();

    /// <summary>(new balance, change). Change is negative when spending.</summary>
    public event Action<int, int> CreditsChanged;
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

    public ShipState State
    {
        get
        {
            EnsureState();
            return state;
        }
    }

    public string Id => State.id;
    public int Credits => State.credits;
    public int CargoUnitsUsed => State.CargoUnitsUsed;
    public int CargoUnitsMax => State.cargoUnitsMax;
    public bool IsCargoFull => State.IsCargoFull;

    public ShipHullDefinition Hull => hull;
    public int BaseCargoUnits => hull != null ? hull.baseCargoUnits : baseCargoUnits;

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

    /// <summary>This ship's mining laser (on a child object).</summary>
    public LaserController Laser
    {
        get
        {
            if (laser == null)
                laser = GetComponentInChildren<LaserController>(true);
            return laser;
        }
    }

    public TractorBeam Tractor
    {
        get
        {
            if (tractor == null)
                tractor = GetComponentInChildren<TractorBeam>(true);
            return tractor;
        }
    }

    public PlayerMovement Movement
    {
        get
        {
            if (movement == null)
                movement = GetComponentInChildren<PlayerMovement>(true);
            return movement;
        }
    }

    private void Awake()
    {
        EnsureState();
        EnsureStartingParts();
    }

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
        hullId = hull != null ? hull.Id : hullId,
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
        ItemInstance instance = ItemInstance.Create(item, source);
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

        GameSession session = GameSession.Current;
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
            if (slot == UpgradeSlot.MiningLaser && AI_Manager.Instance != null)
                AI_Manager.Instance.TriggerMessage("LaserUpgraded");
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
                    Movement.ApplyPart(part, condition);
                break;
            // Hyperdrive, FuelTank and Cosmetic have nothing to drive yet (step 16 and later).
        }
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
            hullId = !string.IsNullOrEmpty(saved.hullId) ? saved.hullId : hull != null ? hull.Id : hullId,
            name = string.IsNullOrEmpty(saved.name) ? shipName : saved.name,
            credits = Mathf.Max(0, saved.credits),
            fuel = saved.fuel,
            hullCondition = Mathf.Clamp01(saved.hullCondition),
            cargoUnitsMax = BaseCargoUnits,
            cargo = SaveRestore.ResolveCargo(saved.cargo, content, shipId),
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

    // ---------------------------------------------------------------- Binding

    private static bool warnedFallback;

    /// <summary>
    /// The ship a HUD or port component should use: the one assigned in the Inspector, else a Ship
    /// on a parent, else the first Ship in the scene (fine while there is one ship; split-screen in
    /// step 11 assigns them explicitly).
    /// </summary>
    public static Ship Resolve(Component requester, Ship assigned)
    {
        if (assigned != null)
            return assigned;

        Ship ship = requester != null ? requester.GetComponentInParent<Ship>() : null;
        if (ship != null)
            return ship;

        ship = FindAnyObjectByType<Ship>();
        if (ship == null)
            Debug.LogError($"{(requester ? requester.name : "?")}: no Ship component in the scene. Add Ship to the PlayerShip object.", requester);
        else if (!warnedFallback)
        {
            warnedFallback = true;
            Debug.Log($"[Ship] Components without an assigned Ship are using '{ship.name}'.", ship);
        }
        return ship;
    }
}
