using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The running game: owns the UniverseState (sim clock, item ledger, item history, markets,
/// economy), the save service, and the content database. One per scene, on the GameSession
/// object. Everything that needs it gets it through an Inspector field (no global lookup).
/// </summary>
[DisallowMultipleComponent]
public class GameSession : MonoBehaviour
{
    [Tooltip("Assets/Data/ContentDatabase.asset. Used to look content up by id.")]
    [SerializeField, Required] private ContentDatabase content;

    [Tooltip("Home system: where a position outside every system's area counts as being (ships start here).")]
    [SerializeField, Required] private SolarSystemDefinition currentSystem;

    [Tooltip("Every system's area in the scene and its Jump Rings (step 16b).")]
    [SerializeField, Required] private Galaxy galaxy;

    [Tooltip("Every player ship in the scene. Saved, loaded and ticked in this order.")]
    [SerializeField, Required] private List<Ship> ships = new List<Ship>();

    [Header("Saving")]
    [Tooltip("Slot used for autosave and for loading on start.")]
    [SerializeField, Min(0)] private int autosaveSlot = 0;
    [Tooltip("On start, load the autosave slot if it exists, otherwise start a new game in it.")]
    [SerializeField] private bool loadOnStart = true;

    [Header("Ship-to-ship docking")]
    [SerializeField] private DockingRules dockingRules = new DockingRules();

    private UniverseState universe = new UniverseState();
    private bool autosavePending;
    private bool autosaveBlocked;
    private float nextGoalUpdate;

    public UniverseState Universe => universe;
    public SimClock Clock => universe.clock;
    public ItemLedger Ledger => universe.ledger;
    public ContentDatabase Content => content;
    public SaveService Saves { get; private set; }
    /// <summary>Port markets: prices, buying and selling. State is in Universe.markets.</summary>
    public MarketService Markets { get; private set; }
    /// <summary>The economy tick: production, NPC traders, market events, price drift, perishing.</summary>
    public EconomySimulation Economy { get; private set; }
    /// <summary>Item spawns, variants, names and variant prices.</summary>
    public ItemCatalog Items { get; private set; }
    /// <summary>Delivery contracts for Living Cargo. State is in Universe.deliveries.</summary>
    public DeliveryService Deliveries { get; private set; }
    /// <summary>What everyone says (step 13a): dialog_lines.csv picked by trigger, speaker, tone and conditions.</summary>
    public DialogService Dialog { get; private set; }
    /// <summary>Ship-to-ship docking and trading (step 12).</summary>
    public DockingService Docking { get; private set; }
    /// <summary>Community goals on the real-time clock (step 15). State is in Universe.goals.</summary>
    public GoalService Goals { get; private set; }
    public DockingRules DockingRules => dockingRules;
    public int AutosaveSlot => autosaveSlot;

    /// <summary>The player ships, in save order.</summary>
    public IReadOnlyList<Ship> Ships => ships;

    /// <summary>Every upgrade part in the content database (built once).</summary>
    public IReadOnlyList<UpgradeDefinition> Upgrades =>
        content != null ? content.All<UpgradeDefinition>() : (IReadOnlyList<UpgradeDefinition>)new List<UpgradeDefinition>();

    /// <summary>True when autosave is off because the slot couldn't be loaded (so it isn't overwritten).</summary>
    public bool AutosaveBlocked => autosaveBlocked;

    public SolarSystemDefinition HomeSystem => currentSystem;
    public Galaxy Galaxy => galaxy;

    /// <summary>The system a scene position is in (step 16b: crews can be in different systems).</summary>
    public SolarSystemDefinition SystemAt(Vector2 world)
    {
        StarSystemRegion region = galaxy != null ? galaxy.RegionAt(world) : null;
        return region != null && region.System != null ? region.System : currentSystem;
    }

    public string SystemIdAt(Vector2 world)
    {
        SolarSystemDefinition system = SystemAt(world);
        return system != null ? system.Id : "";
    }

    private void Awake()
    {
        if (!Wiring.Check(this))
            return;
        Saves = new SaveService(this, new PcSaveStorage());
        Items = new ItemCatalog(content);
        Markets = new MarketService(() => universe, content, MarketService.FindSettings(content))
        {
            VariantMultiplier = Items.ValueMultiplier,
        };
        Economy = new EconomySimulation(() => universe, content, Markets);
        Economy.Ticked += OnEconomyTick;
        Dialog = new DialogService(() => content.All<DialogLineDefinition>(), () => Time.unscaledTimeAsDouble);
        Deliveries = new DeliveryService(() => universe, content, Dialog);
        Docking = new DockingService(() => universe.clock.Now,
            (e, item, from, to, price) => Record(e, item, fromShipId: from.IsNpc ? "" : from.Id, toShipId: to.IsNpc ? "" : to.Id,
                price: price, npcId: from.IsNpc ? from.Id : to.IsNpc ? to.Id : ""),
            () => Markets.Settings.fuelMinReserve);
        Goals = new GoalService(() => universe, () => content.All<GoalTemplateDefinition>(), GoalService.UnixNow, () => Markets.Settings);
        Goals.News += OnGoalNews;
        Items.GoalRunning = Goals.IsRunning;
        Economy.GoalPriceMultiplier = GoalDemand;
        Markets.SaleBonus = (portId, item) => Goals.PerkFactor(SystemIdOf(portId), GoalPerk.SellBonus, item);
        Economy.NpcHandIn = NpcHandIn;
        Economy.BoardOffers = ShuttleOffers;
        Economy.PassengerDelivered += OnNpcPassengerDelivered;
    }

    private void OnEnable()
    {
        foreach (Ship ship in ships)
            if (ship != null)
                ship.CargoAdded += OnCargoAdded;
    }

    private void OnDisable()
    {
        foreach (Ship ship in ships)
            if (ship != null)
                ship.CargoAdded -= OnCargoAdded;
    }

    /// <summary>A passenger picked up in space starts their delivery contract.</summary>
    private void OnCargoAdded(ItemInstance item)
    {
        if (!DeliveryService.IsPassenger(item))
            return;
        foreach (Ship ship in ships)
            if (ship != null && ship.Id == item.shipId)
                Deliveries.EnsureContract(ship, item, ship.SystemId, universe.clock.Now);
    }

    /// <summary>Board passengers an NPC Shuttle may take: the port's offers, less any a crew is carrying right now.</summary>
    private IReadOnlyList<DeliveryOffer> ShuttleOffers(SpacePortDefinition port) =>
        Deliveries.BoardOffers(port).FindAll(o => o.delivery != null && !Deliveries.IsCarried(o.delivery.Id));

    /// <summary>Crews in that port's system hear the Shuttle drop its passenger off, on open comms.</summary>
    private void OnNpcPassengerDelivered(NpcTraderState npc, NpcPassenger passenger, SpacePortDefinition port)
    {
        string systemId = port.system != null ? port.system.Id : "";
        NpcTraderArchetype archetype = Economy.FindArchetype(npc.archetypeId);
        string personality = archetype != null ? archetype.personalityKey : "";
        foreach (Ship ship in ships)
            if (ship != null && ship.isActiveAndEnabled && ship.SystemId == systemId)
                ship.Hear(ship.Ask(SpeakerKind.Trader, personality, port.Id), npc.name, DialogTriggers.NpcPassengerDelivered,
                    ("passenger", passenger.name), ("port", Deliveries.PortName(port.Id)));
    }

    /// <summary>Lands the ship's passengers bound for this port, pays them out and writes a ledger row each.</summary>
    public List<DeliveryResult> CompleteDeliveries(Ship ship, SpacePortDefinition port)
    {
        GoalState goal = Goals.GoalAt(port.Id);
        GoalTemplateDefinition template = Goals.Template(goal);
        bool moveIn = template != null && template.twist == GoalTwist.DeliveredHere;
        bool CountsForGoal(DeliveryState s) =>
            moveIn && content.TryGet(s.itemId, out CollectibleItem passenger) && template.Accepts(passenger);

        List<DeliveryResult> results = Deliveries.CompleteAt(ship, port, port.system != null ? port.system.Id : ship.SystemId, universe.clock.Now,
            CountsForGoal);
        int points = 0;
        foreach (DeliveryResult r in results)
        {
            Record(LedgerEvent.Delivered, r.passenger, fromShipId: ship.Id, portId: port.Id, price: r.reward + r.bonus);
            if (CountsForGoal(r.state))
                points += GoalService.Points(template, r.passenger, r.passenger.Resolve(content), Items.ValueMultiplier(r.passenger));
        }
        if (points > 0 && Goals.Contribute(goal, ship.Id, points, 0))
            ship.Post("Community Board", $"{GoalService.Title(template, goal)}: +{points} pts for the passengers you brought. Welcome to their new home!",
                DialogChannel.OpenComms);
        return results;
    }

    private void Start()
    {
        if (!loadOnStart)
            return;

        if (Saves.Storage.Exists(autosaveSlot))
        {
            if (!Saves.Load(autosaveSlot))
            {
                autosaveBlocked = true;
                Debug.LogError($"[GameSession] Slot {autosaveSlot} couldn't be loaded, so autosave is off to keep that file safe. {Saves.LastError}", this);
            }
        }
        else
        {
            Saves.NewGame(autosaveSlot);
        }
    }

    private void Update()
    {
        universe.clock.Advance(Time.deltaTime); // deltaTime is 0 while paused, so the economy pauses too
        if (Time.timeScale > 0f)
            universe.playtimeSeconds += Time.unscaledDeltaTime;
        Economy.Advance(universe.clock.Now);
        if (Time.unscaledTime >= nextGoalUpdate)
        {
            nextGoalUpdate = Time.unscaledTime + 1f; // goals run on the real clock, even while paused
            Goals.Update();
            NoteVisits();
        }
    }

    /// <summary>
    /// Marks the systems crews are in as visited (the galaxy map names them), and clears a crew's
    /// picked destination once they've arrived.
    /// </summary>
    private void NoteVisits()
    {
        foreach (Ship ship in ships)
        {
            if (ship == null || !ship.isActiveAndEnabled)
                continue;
            string systemId = ship.SystemId;
            if (systemId.Length == 0)
                continue;
            if (!universe.visitedSystemIds.Contains(systemId))
                universe.visitedSystemIds.Add(systemId);
            if (ship.MapDestinationId == systemId)
                ship.MapDestinationId = "";
        }
    }

    /// <summary>
    /// The crew's route to the system they picked on the galaxy map, with their Hyperdrive's range.
    /// Null when they haven't picked one (or are there already).
    /// </summary>
    public GalaxyRoute PlannedRoute(Ship ship)
    {
        if (ship == null || ship.MapDestinationId.Length == 0 || ship.MapDestinationId == ship.SystemId)
            return null;
        if (!content.TryGet(ship.MapDestinationId, out SolarSystemDefinition destination))
            return null;
        return GalaxyRoutes.Find(content.All<JumpRingDefinition>(), ship.StarSystem, destination, ship.JumpRange, Markets.Settings.fuelPerJumpUnit);
    }

    /// <summary>True once any crew in this save has been to this system.</summary>
    /// <summary>A system's type: the type of its port (each system has one port type). Null if it has no port.</summary>
    public SpacePortDefinition.PortType? SystemType(SolarSystemDefinition system)
    {
        if (system != null && content != null)
            foreach (SpacePortDefinition port in content.All<SpacePortDefinition>())
                if (port.system == system && !port.Retired)
                    return port.portType;
        return null;
    }

    /// <summary>"Blue System · City": a system's name and type.</summary>
    public string SystemTitle(SolarSystemDefinition system)
    {
        if (system == null)
            return "";
        string name = string.IsNullOrWhiteSpace(system.displayName) ? system.Id : system.displayName;
        SpacePortDefinition.PortType? type = SystemType(system);
        return type.HasValue ? $"{name} · {type.Value}" : name;
    }

    public bool HasVisited(string systemId) => universe.visitedSystemIds.Contains(systemId);

    /// <summary>Replaces the universe (load / new game).</summary>
    public void SetUniverse(UniverseState state)
    {
        universe = state ?? new UniverseState();
        Economy?.EnsureSeed();
        Economy?.ResolveNpcCargo(); // loaded NPC cargo knows its items again (cargo units, perishing)
    }

    /// <summary>After each economy tick: the crews' perishables go off, with a ledger row each.</summary>
    private void OnEconomyTick(double now)
    {
        foreach (Ship ship in ships)
            if (ship != null)
                foreach (ItemInstance item in ship.ExpirePerished(now, content))
                    Record(LedgerEvent.Perished, item, fromShipId: ship.Id);
    }

    // ---------------------------------------------------------------- Autosave

    /// <summary>Queue an autosave of the session's slot; written at the end of this frame.</summary>
    public void RequestAutosave(string reason)
    {
        if (autosaveBlocked || autosavePending || !isActiveAndEnabled)
            return;
        autosavePending = true;
        StartCoroutine(AutosaveAtEndOfFrame(reason));
    }

    private IEnumerator AutosaveAtEndOfFrame(string reason)
    {
        yield return new WaitForEndOfFrame(); // after physics, scripts and rendering: never mid-physics
        autosavePending = false;
        Debug.Log($"[Save] Autosave ({reason}).");
        Saves.Save(autosaveSlot);
    }

    private void SaveNow(string reason)
    {
        if (autosaveBlocked || Saves == null || !enabled)
            return;
        Debug.Log($"[Save] Autosave ({reason}).");
        Saves.Save(autosaveSlot);
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            SaveNow("app paused"); // the app may be suspended before the frame ends
    }

    private void OnApplicationQuit() => SaveNow("quit");

    /// <summary>
    /// What an item is worth at a place: the best price a port in that system pays for it now,
    /// else its base value. Ship-to-ship offers start at this price.
    /// </summary>
    public int LocalPrice(ItemInstance item, Vector2 where)
    {
        CollectibleItem definition = item != null ? item.Resolve(content) : null;
        if (definition == null)
            return 0;
        int best = 0;
        SolarSystemDefinition system = SystemAt(where);
        foreach (SpacePortDefinition port in content.All<SpacePortDefinition>())
            if (port.system == system && !port.Retired && Markets.SellsItem(port.Id, definition))
                best = Mathf.Max(best, Markets.QuoteSale(port.Id, item));
        return best > 0 ? best : Mathf.Max(1, definition.baseValue);
    }

    // ---------------------------------------------------------------- Community goals

    /// <summary>Every crew hears goal news on open comms; the save keeps up.</summary>
    private void OnGoalNews(GoalNews news)
    {
        foreach (Ship ship in ships)
            if (ship != null)
                ship.Post("Community Board", news.text, DialogChannel.OpenComms);
        RequestAutosave($"goal {news.kind}");
    }

    /// <summary>A goal explained in plain words: what counts, where to find it, rules, where to hand in.</summary>
    public GoalBrief Brief(GoalState goal)
    {
        GoalTemplateDefinition template = Goals.Template(goal);
        return GoalBriefs.Build(template, goal, goal != null ? Goals.SecondsLeft(goal) : 0,
            content.All<CollectibleItem>(), content.All<ItemCategoryDefinition>(), Items.Spawns, PortsSelling, Markets.Settings.goalPerkHours);
    }

    /// <summary>Ports where a crew can buy this item (they have the Buy service and stock it).</summary>
    private IEnumerable<SpacePortDefinition> PortsSelling(CollectibleItem item)
    {
        foreach (SpacePortDefinition port in content.All<SpacePortDefinition>())
            if (!port.Retired && (port.services & SpacePortDefinition.PortServices.Buy) != 0 && Markets.SellsItem(port.Id, item))
                yield return port;
    }

    private string SystemIdOf(string portId)
    {
        return content.TryGet(portId, out SpacePortDefinition port) && port.system != null ? port.system.Id : "";
    }

    /// <summary>The price factor a met goal's perk gives at this port (1 = none).</summary>
    public float PerkFactor(SpacePortDefinition port, GoalPerk kind) =>
        port != null && port.system != null ? Goals.PerkFactor(port.system.Id, kind) : 1f;

    /// <summary>"20% off fuel" for the perk running in this system, or "".</summary>
    public string PerkLabel(SolarSystemDefinition system)
    {
        GoalTemplateDefinition template = Goals.Template(system != null ? Goals.PerkGoalIn(system.Id) : null);
        return GoalService.PerkLabel(template, GoalItemsName(template));
    }

    /// <summary>"20% off fuel · 1h 12m left" for the perk running in this system, or "".</summary>
    public string PerkLine(SolarSystemDefinition system)
    {
        string label = PerkLabel(system);
        return label.Length > 0 ? $"{label} · {GoalService.FormatTime(Goals.PerkSecondsLeft(Goals.PerkGoalIn(system.Id)))} left" : "";
    }

    /// <summary>The goal's item kinds by name ("Refinable", "Food and Drink and Tech").</summary>
    public string GoalItemsName(GoalTemplateDefinition template)
    {
        if (template == null)
            return "";
        var names = new List<string>();
        foreach (string categoryId in template.acceptedCategoryIds)
        {
            names.Add(content.TryGet(categoryId, out ItemCategoryDefinition category) && !string.IsNullOrWhiteSpace(category.displayName)
                ? category.displayName : categoryId);
        }
        foreach (CollectibleItem item in template.acceptedItems)
            if (item != null && !template.acceptedCategoryIds.Contains(item.CategoryId))
                names.Add(string.IsNullOrWhiteSpace(item.itemName) ? item.name : item.itemName);
        return names.Count > 0 ? string.Join(" and ", names) : "goal items";
    }

    /// <summary>While a goal runs, its drop-off ports pay more for the goal's items, so NPC traders bring some.</summary>
    private float GoalDemand(string portId, CollectibleItem item)
    {
        GoalState goal = Goals.GoalAt(portId);
        GoalTemplateDefinition template = Goals.Template(goal);
        return template != null && template.Accepts(item) ? Mathf.Max(1f, Markets.Settings.goalDemandMultiplier) : 1f;
    }

    /// <summary>
    /// An NPC trader selling at a goal's drop-off port hands the item in instead, if it counts and the
    /// NPCs' share of the target isn't used up. Returns the credits paid, or -1 to sell as usual.
    /// </summary>
    private int NpcHandIn(NpcTraderState npc, SpacePortDefinition port, ItemInstance item)
    {
        GoalState goal = port != null ? Goals.GoalAt(port.Id) : null;
        GoalTemplateDefinition template = Goals.Template(goal);
        CollectibleItem definition = item != null ? item.Resolve(content) : null;
        if (template == null || GoalService.Check(template, goal, item, definition, false, Items.ValueMultiplier(item)) != GoalRefusal.None)
            return -1;
        int points = GoalService.Points(template, item, definition, Items.ValueMultiplier(item));
        int portPrice = Markets.SellsItem(port.Id, definition) ? Markets.QuoteSale(port.Id, item) : 0;
        int credits = GoalService.Price(template, definition, portPrice);
        string name = string.IsNullOrEmpty(npc.name) ? npc.id : npc.name;
        if (!Goals.Contribute(goal, npc.id, points, credits, name))
            return -1;
        Record(LedgerEvent.Contributed, item, portId: port.Id, price: credits, npcId: npc.id);
        return credits;
    }

    /// <summary>
    /// Gives a docking crew what goals met since they last docked owe them: the bonus, the goal's badge
    /// and its engine trail, with one comms line per goal. Badges and trails are also granted for
    /// rewards already paid (saves from before step 15d).
    /// </summary>
    public int ClaimGoalBonuses(Ship ship)
    {
        if (ship == null)
            return 0;
        int total = 0;
        var paid = new HashSet<GoalReward>();
        foreach ((GoalState _, GoalReward reward) in Goals.ClaimBonuses(ship.Id))
        {
            ship.AddCredits(reward.bonusCredits);
            total += reward.bonusCredits;
            paid.Add(reward);
        }

        bool changed = paid.Count > 0;
        foreach ((GoalState goal, GoalReward reward) in Goals.RewardsFor(ship.Id))
        {
            (bool badge, bool trail) = CrewRewards.Grant(ship.State, goal, reward.cosmeticId, System.Math.Max(Goals.Now, 1));
            bool bonus = paid.Contains(reward);
            if (!bonus && !badge && !trail)
                continue;
            changed = true;
            string title = GoalService.Title(Goals.Template(goal), goal);
            var line = new System.Text.StringBuilder(bonus ? $"{title}: +{reward.bonusCredits:N0} credits" : title);
            if (badge)
                line.Append(bonus ? " and" : ":").Append(" a new badge");
            if (trail)
                line.Append($", plus the {CosmeticName(reward.cosmeticId)} engine trail. Fit it free at a paint shop");
            line.Append(". Thank you for helping!");
            ship.Post("Community Board", line.ToString(), DialogChannel.OpenComms);
        }
        if (changed)
            RequestAutosave("goal bonus");
        return total;
    }

    /// <summary>A cosmetic's name, or its id when the content is missing.</summary>
    public string CosmeticName(string cosmeticId) =>
        content.TryGet(cosmeticId, out CosmeticDefinition c) && !string.IsNullOrEmpty(c.displayName) ? c.displayName : cosmeticId;

    /// <summary>The goal that unlocks this cosmetic, or null when none does.</summary>
    public GoalTemplateDefinition GoalUnlocking(CosmeticDefinition cosmetic)
    {
        foreach (GoalTemplateDefinition t in content.All<GoalTemplateDefinition>())
            if (t != null && t.cosmetic == cosmetic)
                return t;
        return null;
    }

    /// <summary>Fits an owned engine trail at a port with a paint shop (the Cosmetics service). Free.</summary>
    public bool FitTrail(Ship ship, SpacePortDefinition port, string cosmeticId)
    {
        if (ship == null || port == null || (port.services & SpacePortDefinition.PortServices.Cosmetics) == 0)
            return false;
        if (!ship.FitTrail(cosmeticId))
            return false;
        RequestAutosave("trail");
        return true;
    }

    /// <summary>
    /// "About +X credits per trip after fuel" for this crew: a full hold of the goal's lowest-paying
    /// item at the drop-off, minus the fuel there and back from where the ship is.
    /// </summary>
    public string TripEstimate(Ship ship, GoalState goal)
    {
        GoalTemplateDefinition template = Goals.Template(goal);
        SolarSystemDefinition home = template != null ? template.System : null;
        if (ship == null || home == null || goal.status != GoalStatus.Active)
            return "";
        int pay = int.MaxValue;
        SpacePortDefinition dropoff = template.dropoffPorts.Find(p => p != null);
        foreach (CollectibleItem item in content.All<CollectibleItem>())
            if (template.Accepts(item))
            {
                int portPrice = dropoff != null && Markets.SellsItem(dropoff.Id, item) ? Markets.PortBuyPrice(dropoff.Id, item) : 0;
                pay = Mathf.Min(pay, GoalService.Price(template, item, portPrice));
            }
        if (pay == int.MaxValue)
            return "";
        EconomySettings settings = Markets.Settings;
        int fuel = GoalTrips.RouteFuel(content.All<JumpRingDefinition>(), ship.StarSystem, home, ship.JumpRange, settings.fuelPerJumpUnit);
        if (fuel < 0)
            return $"Your Hyperdrive can't reach {home.displayName} yet.";
        int trip = GoalTrips.PerTrip(ship.CargoUnitsMax, pay, fuel, settings.fuelPrice);
        return trip > 0 ? $"About +{trip:N0} credits per trip after fuel." : "A trip from here costs about as much fuel as it pays.";
    }

    /// <summary>A crew's name from its ship id (for the goal board's top crews).</summary>
    public string ShipName(string shipId)
    {
        foreach (Ship ship in ships)
            if (ship != null && ship.Id == shipId)
                return ship.DisplayName;
        return shipId;
    }

    /// <summary>What handing this cargo item in at this port would add and pay, or why it can't.</summary>
    public GoalHandIn QuoteHandIn(Ship ship, SpacePortDefinition port, ItemInstance item)
    {
        var quote = new GoalHandIn { refusal = GoalRefusal.NotWanted, item = item };
        GoalState goal = port != null ? Goals.GoalAt(port.Id) : null;
        if (ship == null || goal == null || item == null)
            return quote;
        quote.goal = goal;
        GoalTemplateDefinition template = Goals.Template(goal);
        CollectibleItem definition = item.Resolve(content);
        DeliveryState delivery = Deliveries.Find(item.instanceId);
        quote.refusal = GoalService.Check(template, goal, item, definition, delivery != null && delivery.status == DeliveryStatus.Carrying,
            Items.ValueMultiplier(item));
        if (quote.refusal != GoalRefusal.None)
            return quote;
        quote.points = GoalService.Points(template, item, definition, Items.ValueMultiplier(item));
        int portPrice = Markets.SellsItem(port.Id, definition) ? Markets.QuoteSale(port.Id, item) : 0;
        quote.credits = GoalService.Price(template, definition, portPrice);
        return quote;
    }

    /// <summary>Hands a cargo item in to the goal at this port: pays at once and writes a ledger row.</summary>
    public GoalHandIn HandIn(Ship ship, SpacePortDefinition port, string instanceId)
    {
        GoalHandIn quote = QuoteHandIn(ship, port, ship != null ? ship.FindCargo(instanceId) : null);
        if (quote.refusal != GoalRefusal.None)
            return quote;
        ItemInstance item = ship.RemoveCargo(instanceId);
        if (item == null || !Goals.Contribute(quote.goal, ship.Id, quote.points, quote.credits))
        {
            if (item != null)
                ship.AddCargo(item);
            quote.refusal = GoalRefusal.NotWanted;
            return quote;
        }
        ship.AddCredits(quote.credits);
        Record(LedgerEvent.Contributed, item, fromShipId: ship.Id, portId: port.Id, price: quote.credits);
        return quote;
    }

    // ---------------------------------------------------------------- Codex

    /// <summary>
    /// A first find for this universe: the finding crew's Ship AI cheers and they get the Codex bonus;
    /// every other crew hears who found it on open comms.
    /// </summary>
    private void OnFirstFind(string finderId, ItemInstance item)
    {
        string name = Items != null ? Items.NameOf(item) : item.itemId;
        int bonus = Markets != null ? Markets.Settings.codexFirstFindBonus : 0;
        Ship finder = null;
        foreach (Ship ship in ships)
            if (ship != null && ship.Id == finderId)
                finder = ship;
        if (finder != null && bonus > 0)
            finder.AddCredits(bonus);
        finder?.Say(DialogTriggers.CodexFirstFind, ("item", name), ("credits", bonus.ToString("N0")));
        string who = finder != null ? finder.DisplayName : "A crew";
        foreach (Ship ship in ships)
            if (ship != null && ship != finder && ship.isActiveAndEnabled)
                ship.Post("Codex", $"{who} found the very first {name}! It's in the Codex now.", DialogChannel.OpenComms);
    }

    // ---------------------------------------------------------------- Ledger

    /// <summary>
    /// Writes a ledger row stamped with the current sim time. An item collected or mined from space,
    /// or one that went off aboard, also goes in the Codex if it's the first of its item and variant.
    /// </summary>
    public LedgerRow Record(LedgerEvent eventType, ItemInstance item, string fromShipId = "", string toShipId = "", string portId = "", int price = 0, string npcId = "")
    {
        if (eventType == LedgerEvent.Collected || eventType == LedgerEvent.Mined || eventType == LedgerEvent.Perished)
        {
            string finderId = eventType == LedgerEvent.Perished ? fromShipId : toShipId;
            CodexEntry first = Codex.NoteFind(universe.codex, item, finderId, universe.clock.Now);
            if (first != null)
                OnFirstFind(finderId, item);
        }
        LedgerRow row = universe.ledger.Record(eventType, item != null ? item.instanceId : "", item != null ? item.itemId : "", universe.clock.Now, fromShipId, toShipId, portId, price);
        row.npcId = npcId ?? "";
        return row;
    }
}
