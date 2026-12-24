using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The economy tick (Docs/DataDesign.md, "Simulation tick"). Runs on a fixed tick in sim time,
/// separate from frame rate, and pauses with the game. Each tick, in order:
///   0. start and end market events (seeded random schedule);
///   1. production and consumption for every port market, clamped to 0..max_stock;
///   2. NPC traders: spawn up to their population; arrivals sell, buy and pick the next port
///      (Shuttles drop off and board passengers instead);
///   3. step every shown price toward the stock-based price by at most max_price_step;
///   4. perishables in NPC cargo go off (crews' cargo goes off via the Ticked event).
/// NPCs are timers only here: no physics or sprites (visible NPC ships are step 7b).
/// Every random choice comes from the universe seed and the tick number, so a universe replays
/// the same way.
/// </summary>
public class EconomySimulation
{
    private readonly Func<UniverseState> universe;
    private readonly ContentDatabase content;

    public MarketService Markets { get; }
    public EconomySettings Settings => Markets.Settings;

    /// <summary>After each tick, with its sim time. GameSession expires the crews' perishables here; open UIs refresh.</summary>
    public event Action<double> Ticked;
    public event Action<MarketEventDefinition> EventStarted;
    public event Action<MarketEventDefinition> EventEnded;

    /// <summary>
    /// Extra price multiplier at a port for an item, on top of market events: community goals raise
    /// demand at their drop-off ports (step 15b). Null = none.
    /// </summary>
    public Func<string, CollectibleItem, float> GoalPriceMultiplier { get; set; }

    /// <summary>
    /// Offered each item an NPC is about to sell. Returns the credits the NPC got for handing it in to
    /// a community goal instead, or -1 to sell it to the market as usual. Null = NPCs never hand in.
    /// </summary>
    public Func<NpcTraderState, SpacePortDefinition, ItemInstance, int> NpcHandIn { get; set; }

    /// <summary>The passengers waiting on a port's delivery board for a Shuttle. Null = Shuttles carry no one.</summary>
    public Func<SpacePortDefinition, IReadOnlyList<DeliveryOffer>> BoardOffers { get; set; }

    /// <summary>A Shuttle dropped a passenger off at a port.</summary>
    public event Action<NpcTraderState, NpcPassenger, SpacePortDefinition> PassengerDelivered;

    private List<SpacePortDefinition> ports;
    private List<NpcTraderArchetype> archetypes;
    private List<MarketEventDefinition> events;
    private List<CollectibleItem> items;

    public EconomySimulation(Func<UniverseState> universe, ContentDatabase content, MarketService markets)
    {
        this.universe = universe ?? throw new ArgumentNullException(nameof(universe));
        this.content = content;
        Markets = markets ?? throw new ArgumentNullException(nameof(markets));
        Markets.PriceModifier = EventPriceMultiplier;
    }

    private UniverseState U => universe();

    public EconomyState State
    {
        get
        {
            UniverseState u = U;
            return u.economy ??= new EconomyState();
        }
    }

    /// <summary>Ports that exist in the game (retired ones are left out).</summary>
    public IReadOnlyList<SpacePortDefinition> Ports => ports ??= Load<SpacePortDefinition>().FindAll(p => !p.Retired);
    public IReadOnlyList<NpcTraderArchetype> Archetypes => archetypes ??= Load<NpcTraderArchetype>();
    public IReadOnlyList<MarketEventDefinition> Events => events ??= Load<MarketEventDefinition>();
    private IReadOnlyList<CollectibleItem> Items => items ??= Load<CollectibleItem>();

    private List<T> Load<T>() where T : ContentDefinition
    {
        var list = content != null ? content.GetAll<T>() : new List<T>();
        list.RemoveAll(x => x == null || string.IsNullOrEmpty(x.Id));
        list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id)); // stable order keeps seeded runs repeatable
        return list;
    }

    /// <summary>The port with this id, or null.</summary>
    public SpacePortDefinition FindPort(string portId) => Port(portId);

    /// <summary>The NPC archetype with this id, or null.</summary>
    public NpcTraderArchetype FindArchetype(string archetypeId) => Archetype(archetypeId);

    private SpacePortDefinition Port(string portId)
    {
        foreach (SpacePortDefinition p in Ports)
            if (p.Id == portId)
                return p;
        return null;
    }

    // ---------------------------------------------------------------- Driving the tick

    /// <summary>Makes sure the universe has a seed (new games and saves from before step 7).</summary>
    public void EnsureSeed()
    {
        UniverseState u = U;
        if (u.seed == 0)
            u.seed = new System.Random().Next(1, int.MaxValue);
    }

    /// <summary>Runs every tick that is due by sim time now (at most Max Ticks Per Frame; the rest next frame).</summary>
    public int Advance(double now)
    {
        EconomyState state = State;
        float tick = Mathf.Max(0.1f, Settings.tickSeconds);
        if (state.nextTickAt <= 0)
            state.nextTickAt = now + tick;

        int ran = 0;
        while (now >= state.nextTickAt && ran < Settings.maxTicksPerFrame)
        {
            RunTick(state.nextTickAt);
            state.nextTickAt += tick;
            ran++;
        }
        return ran;
    }

    /// <summary>Runs one tick at sim time now, whatever the schedule (tests and the inspector's Run Tick button).</summary>
    public void RunTick(double now)
    {
        EnsureSeed();
        EconomyState state = State;
        var rng = new System.Random(unchecked(U.seed * 486187739 + (int)state.tickCount * 16777619));
        state.tickCount++;

        UpdateEvents(now, rng);
        ProduceAndConsume();
        UpdateNpcs(now, rng);
        StepPrices();
        ExpireNpcPerishables(now);

        Ticked?.Invoke(now);
    }

    // ---------------------------------------------------------------- 0. Market events

    public bool IsActive(string eventId) => FindActive(eventId) != null;

    private ActiveMarketEvent FindActive(string eventId)
    {
        foreach (ActiveMarketEvent e in State.activeEvents)
            if (e.eventId == eventId)
                return e;
        return null;
    }

    /// <summary>Active events at this port (for the port UI banner).</summary>
    public List<MarketEventDefinition> ActiveEventsAt(SpacePortDefinition port)
    {
        var list = new List<MarketEventDefinition>();
        foreach (ActiveMarketEvent active in State.activeEvents)
        {
            MarketEventDefinition def = EventDef(active.eventId);
            if (def != null && port != null && (def.port != null ? def.port == port : def.system == null || def.system == port.system))
                list.Add(def);
        }
        return list;
    }

    private MarketEventDefinition EventDef(string id)
    {
        foreach (MarketEventDefinition e in Events)
            if (e.Id == id)
                return e;
        return null;
    }

    /// <summary>Starts an event now (by hand, or a community goal later). False if it's unknown or already running.</summary>
    public bool StartEvent(string eventId, double now)
    {
        MarketEventDefinition def = EventDef(eventId);
        if (def == null || IsActive(eventId))
            return false;
        State.activeEvents.Add(new ActiveMarketEvent { eventId = eventId, startedAt = now, endsAt = now + def.durationSeconds });
        Debug.Log($"[Economy] Market event started: {def.displayName} ({def.Id}), {def.durationSeconds:0}s.");
        EventStarted?.Invoke(def);
        return true;
    }

    /// <summary>Ends an event now and starts its cooldown. False if it isn't running.</summary>
    public bool EndEvent(string eventId, double now)
    {
        ActiveMarketEvent active = FindActive(eventId);
        if (active == null)
            return false;
        State.activeEvents.Remove(active);
        MarketEventDefinition def = EventDef(eventId);
        TimedEntry.Set(State.eventCooldowns, eventId, now + (def != null ? def.cooldownSeconds : 0));
        Debug.Log($"[Economy] Market event ended: {(def != null ? def.displayName : eventId)}.");
        if (def != null)
            EventEnded?.Invoke(def);
        return true;
    }

    private void UpdateEvents(double now, System.Random rng)
    {
        EconomyState state = State;
        foreach (ActiveMarketEvent active in state.activeEvents.ToArray())
            if (now >= active.endsAt || EventDef(active.eventId) == null)
                EndEvent(active.eventId, now);
        TimedEntry.Prune(state.eventCooldowns, now);

        foreach (MarketEventDefinition def in Events)
        {
            double roll = rng.NextDouble(); // drawn for every event so one event's settings don't shift another's luck
            if (def.chancePerHour <= 0 || IsActive(def.Id) || TimedEntry.Get(state.eventCooldowns, def.Id) > now)
                continue;
            double chance = def.chancePerHour * Settings.tickSeconds / 3600.0;
            if (roll < chance)
                StartEvent(def.Id, now);
        }
    }

    /// <summary>Product of the price multipliers of active events at this port for this item, times any goal boost.</summary>
    public float EventPriceMultiplier(string portId, CollectibleItem item) =>
        EventMultiplier(portId, item, e => e.priceMultiplier) * (GoalPriceMultiplier != null ? GoalPriceMultiplier(portId, item) : 1f);

    private float EventMultiplier(string portId, CollectibleItem item, Func<MarketEventDefinition, float> pick)
    {
        List<ActiveMarketEvent> active = State.activeEvents;
        if (active.Count == 0)
            return 1f;
        SpacePortDefinition port = Port(portId);
        float multiplier = 1f;
        foreach (ActiveMarketEvent a in active)
        {
            MarketEventDefinition def = EventDef(a.eventId);
            if (def != null && def.AppliesTo(port, item))
                multiplier *= pick(def);
        }
        return multiplier;
    }

    // ---------------------------------------------------------------- 1. Production and consumption

    private void ProduceAndConsume()
    {
        float hours = Settings.tickSeconds / 3600f;
        foreach (SpacePortDefinition port in Ports)
        {
            foreach (CollectibleItem item in Items)
            {
                PortDemandDefinition demand = Markets.FindDemand(port.Id, item);
                if (demand == null || (demand.productionPerHour <= 0 && demand.consumptionPerHour <= 0))
                    continue;
                float produced = demand.productionPerHour * EventMultiplier(port.Id, item, e => e.productionMultiplier);
                float consumed = demand.consumptionPerHour * EventMultiplier(port.Id, item, e => e.consumptionMultiplier);
                PortMarketRow row = Markets.GetRow(port.Id, item);
                row.stock = Mathf.Clamp(row.stock + (produced - consumed) * hours, 0f, Markets.MaxStock(demand));
            }
        }
    }

    // ---------------------------------------------------------------- 2. NPC traders

    private NpcTraderArchetype Archetype(string id)
    {
        foreach (NpcTraderArchetype a in Archetypes)
            if (a.Id == id)
                return a;
        return null;
    }

    /// <summary>The profit an NPC of this kind wants on top of cost (its own, else the economy default).</summary>
    public float Margin(NpcTraderArchetype a) => a != null && a.minProfitMargin > 0 ? a.minProfitMargin : Settings.npcMinProfitMargin;
    private int MaxCredits(NpcTraderArchetype a) => a != null && a.maxCredits > 0 ? a.maxCredits : Settings.npcMaxCredits;
    private int CargoUnitsMax(NpcTraderArchetype a) => a != null ? a.cargoUnits : 0;

    private int CountInSystem(string systemId)
    {
        int count = 0;
        foreach (NpcTraderState npc in State.npcs)
            if (npc.systemId == systemId)
                count++;
        return count;
    }

    private void UpdateNpcs(double now, System.Random rng)
    {
        SpawnNpc(now, rng);
        foreach (NpcTraderState npc in State.npcs.ToArray())
            if (now >= npc.arriveAt)
                Arrive(npc, now, rng);
    }

    /// <summary>Adds one NPC per tick (so they're staggered) until each archetype has its population, within the caps.</summary>
    private void SpawnNpc(double now, System.Random rng)
    {
        EconomyState state = State;
        if (state.npcs.Count >= Settings.maxNpcsTotal || Ports.Count == 0)
            return;

        NpcTraderArchetype pick = null;
        int pickShortfall = 0;
        foreach (NpcTraderArchetype a in Archetypes)
        {
            int alive = state.npcs.FindAll(n => n.archetypeId == a.Id).Count;
            if (a.population - alive > pickShortfall)
            {
                pick = a;
                pickShortfall = a.population - alive;
            }
        }
        if (pick == null)
            return;

        var homes = new List<SpacePortDefinition>();
        foreach (SpacePortDefinition port in Ports)
        {
            bool home = pick.homeSystems == null || pick.homeSystems.Length == 0 || Array.IndexOf(pick.homeSystems, port.system) >= 0;
            if (home && CountInSystem(SystemId(port)) < Settings.maxNpcsPerSystem)
                homes.Add(port);
        }
        if (homes.Count == 0)
            return;
        SpacePortDefinition start = homes[rng.Next(homes.Count)];

        var npc = new NpcTraderState
        {
            id = $"npc_{state.nextNpcNumber++:000}",
            archetypeId = pick.Id,
            name = PickName(pick, rng),
            credits = pick.startingCredits,
            systemId = SystemId(start),
            originPortId = start.Id,
            destinationPortId = start.Id,
            departedAt = now,
            arriveAt = now + rng.NextDouble() * Settings.tickSeconds * 3, // first stop soon, not all at once
        };
        state.npcs.Add(npc);
        Debug.Log($"[Economy] NPC trader {npc} starts at {start.Id}.");
    }

    private string PickName(NpcTraderArchetype a, System.Random rng)
    {
        string[] pool = a.namePool != null && a.namePool.Length > 0 ? a.namePool : new[] { a.displayName ?? "Trader" };
        var unused = new List<string>();
        foreach (string name in pool)
            if (!State.npcs.Exists(n => n.name == name))
                unused.Add(name);
        List<string> from = unused.Count > 0 ? unused : new List<string>(pool);
        return from[rng.Next(from.Count)];
    }

    private static string SystemId(SpacePortDefinition port) => port != null && port.system != null ? port.system.Id : "";

    private void Arrive(NpcTraderState npc, double now, System.Random rng)
    {
        NpcTraderArchetype archetype = Archetype(npc.archetypeId);
        SpacePortDefinition port = Port(npc.destinationPortId);
        if (archetype == null || port == null)
        {
            Debug.LogWarning($"[Economy] {npc}: archetype or port '{npc.destinationPortId}' is gone; the trader retires.");
            State.npcs.Remove(npc);
            return;
        }
        if (archetype.role == NpcRole.Shuttle)
        {
            Depart(npc, archetype, port, ShuttleAt(npc, archetype, port, now, rng) ?? port, now);
            return;
        }

        SpacePortDefinition boughtFor = null;
        if (TimedEntry.Get(npc.cooldowns, port.Id) <= now)
        {
            SellAt(npc, archetype, port, now);
            boughtFor = BuyAt(npc, archetype, port, now);
            TimedEntry.Set(npc.cooldowns, port.Id, now + Settings.npcPortCooldown);
        }
        TimedEntry.Prune(npc.cooldowns, now);

        SpacePortDefinition next = boughtFor ?? BestPortForCargo(npc, port) ?? RandomOtherPort(port, rng);
        Depart(npc, archetype, port, next ?? port, now);
    }

    /// <summary>
    /// A Shuttle's stop: passengers bound here get off (it's paid each contract's base reward), free
    /// seats fill from this port's delivery board, and it heads for its longest-waiting passenger's
    /// port, or, when empty, a port with passengers waiting.
    /// </summary>
    private SpacePortDefinition ShuttleAt(NpcTraderState npc, NpcTraderArchetype archetype, SpacePortDefinition port, double now, System.Random rng)
    {
        foreach (NpcPassenger p in npc.passengers.ToArray())
        {
            if (p.destinationPortId != port.Id && Port(p.destinationPortId) != null)
                continue; // a passenger whose port is gone gets off here
            npc.passengers.Remove(p);
            npc.credits = Math.Min(npc.credits + p.reward, MaxCredits(archetype));
            PassengerDelivered?.Invoke(npc, p, port);
        }

        int seats = archetype.cargoUnits - npc.passengers.Count;
        if (seats > 0 && BoardOffers != null)
        {
            var offers = new List<DeliveryOffer>(BoardOffers(port));
            while (seats > 0 && offers.Count > 0)
            {
                int pick = rng.Next(offers.Count);
                DeliveryOffer offer = offers[pick];
                offers.RemoveAt(pick);
                if (offer.delivery == null || offer.destination == null || offer.destination == port || NpcCarries(offer.delivery.Id))
                    continue;
                npc.passengers.Add(new NpcPassenger
                {
                    deliveryId = offer.delivery.Id,
                    name = DeliveryService.PassengerName(offer.delivery),
                    destinationPortId = offer.destination.Id,
                    reward = offer.delivery.baseReward,
                    boardedAt = now,
                });
                seats--;
            }
        }

        NpcPassenger first = null;
        foreach (NpcPassenger p in npc.passengers)
            if (first == null || p.boardedAt < first.boardedAt)
                first = p;
        if (first != null)
            return Port(first.destinationPortId);

        var waiting = new List<SpacePortDefinition>();
        if (BoardOffers != null)
            foreach (SpacePortDefinition other in Ports)
                if (other != port && CanEnter(npc, other) && BoardOffers(other).Count > 0)
                    waiting.Add(other);
        return waiting.Count > 0 ? waiting[rng.Next(waiting.Count)] : RandomOtherPort(port, rng);
    }

    /// <summary>True while any NPC Shuttle carries a passenger from this contract.</summary>
    public bool NpcCarries(string deliveryId)
    {
        foreach (NpcTraderState npc in State.npcs)
            foreach (NpcPassenger p in npc.passengers)
                if (p.deliveryId == deliveryId)
                    return true;
        return false;
    }

    private void SellAt(NpcTraderState npc, NpcTraderArchetype archetype, SpacePortDefinition port, double now)
    {
        float margin = Margin(archetype);
        var soldPerItem = new Dictionary<string, int>();
        foreach (ItemInstance item in npc.cargo.ToArray())
        {
            soldPerItem.TryGetValue(item.itemId, out int sold);
            if (sold >= Settings.npcMaxUnitsPerTrade)
                continue;
            int quote = Markets.QuoteSale(port.Id, item);
            bool profitable = quote >= item.purchasePrice * (1f + margin);
            bool heldTooLong = now - item.acquiredAt >= Settings.npcMaxHoldSeconds;
            if (!profitable && !heldTooLong)
                continue;

            int handedIn = NpcHandIn != null ? NpcHandIn(npc, port, item) : -1;
            npc.cargo.Remove(item);
            int price = handedIn >= 0 ? handedIn : Markets.RecordSale(port.Id, item, "", npc.id);
            npc.credits = Math.Min(npc.credits + price, MaxCredits(archetype)); // earnings above the cap are dropped
            soldPerItem[item.itemId] = sold + 1;
        }
    }

    /// <summary>Buys the item with the best price gap to another port, within the caps. Returns that port, or null.</summary>
    private SpacePortDefinition BuyAt(NpcTraderState npc, NpcTraderArchetype archetype, SpacePortDefinition port, double now)
    {
        float margin = Margin(archetype);
        CollectibleItem bestItem = null;
        SpacePortDefinition bestPort = null;
        int bestProfit = 0;
        int bestUnits = 0;

        foreach (MarketListing listing in Markets.Listings(port.Id))
        {
            if (!listing.InStock || !archetype.Allows(listing.item))
                continue;
            int cost = listing.price;
            int byStock = Mathf.FloorToInt(listing.stock * Settings.npcMaxShareOfStock);
            int byRoom = (CargoUnitsMax(archetype) - npc.CargoUnitsUsed) / Math.Max(1, listing.item.cargoUnitsRequired);
            int byCredits = cost > 0 ? npc.credits / cost : 0;
            int units = Math.Min(Math.Min(Settings.npcMaxUnitsPerTrade, byStock), Math.Min(byRoom, byCredits));
            if (units <= 0)
                continue;

            foreach (SpacePortDefinition other in Ports)
            {
                if (other == port || !CanEnter(npc, other))
                    continue;
                int gap = Markets.PortBuyPrice(other.Id, listing.item) - cost;
                if (gap < cost * margin)
                    continue;
                int profit = gap * units;
                if (profit > bestProfit)
                {
                    bestProfit = profit;
                    bestItem = listing.item;
                    bestPort = other;
                    bestUnits = units;
                }
            }
        }
        if (bestItem == null)
            return null;

        int sellAt = Markets.PortBuyPrice(bestPort.Id, bestItem);
        for (int i = 0; i < bestUnits; i++)
        {
            int price = Markets.PortSellPrice(port.Id, bestItem); // rises a little with every unit bought
            if (price > npc.credits || sellAt - price < price * margin)
                break;
            ItemInstance bought = Markets.RecordPurchase(port.Id, bestItem, "", SystemId(port), now, out int paid, npc.id);
            bought.shipId = npc.id;
            npc.credits -= paid;
            npc.cargo.Add(bought);
        }
        return bestPort;
    }

    /// <summary>The port (other than here) that pays the most for what's aboard, or null if the hold is empty.</summary>
    private SpacePortDefinition BestPortForCargo(NpcTraderState npc, SpacePortDefinition here)
    {
        if (npc.cargo.Count == 0)
            return null;
        SpacePortDefinition best = null;
        int bestTotal = -1;
        foreach (SpacePortDefinition other in Ports)
        {
            if (other == here || !CanEnter(npc, other))
                continue;
            int total = 0;
            foreach (ItemInstance item in npc.cargo)
                total += Markets.QuoteSale(other.Id, item);
            if (total > bestTotal)
            {
                bestTotal = total;
                best = other;
            }
        }
        return best;
    }

    private SpacePortDefinition RandomOtherPort(SpacePortDefinition here, System.Random rng)
    {
        var options = new List<SpacePortDefinition>();
        foreach (SpacePortDefinition p in Ports)
            if (p != here)
                options.Add(p);
        return options.Count > 0 ? options[rng.Next(options.Count)] : null;
    }

    /// <summary>False if the port is in another system that already has its NPC limit.</summary>
    private bool CanEnter(NpcTraderState npc, SpacePortDefinition port) =>
        SystemId(port) == npc.systemId || CountInSystem(SystemId(port)) < Settings.maxNpcsPerSystem;

    private void Depart(NpcTraderState npc, NpcTraderArchetype archetype, SpacePortDefinition from, SpacePortDefinition to, double now)
    {
        npc.originPortId = from.Id;
        npc.destinationPortId = to.Id;
        npc.systemId = SystemId(to);
        npc.departedAt = now;
        npc.arriveAt = now + TravelSeconds(from, to, archetype.speed);
    }

    /// <summary>Distance ÷ speed, at least NPC Min Travel Seconds. Between systems the map distance is scaled up.</summary>
    public float TravelSeconds(SpacePortDefinition from, SpacePortDefinition to, float speed) =>
        Mathf.Max(Settings.npcMinTravelSeconds, Distance(from, to) / Mathf.Max(0.01f, speed));

    public float Distance(SpacePortDefinition from, SpacePortDefinition to)
    {
        if (from == null || to == null || from == to)
            return 0f;
        if (from.system == to.system)
            return Vector2.Distance(from.position, to.position);
        Vector2 a = from.system != null ? from.system.mapPosition : Vector2.zero;
        Vector2 b = to.system != null ? to.system.mapPosition : Vector2.zero;
        return Vector2.Distance(a, b) * Settings.systemDistanceScale + from.position.magnitude + to.position.magnitude;
    }

    // ---------------------------------------------------------------- 3. Prices

    private void StepPrices()
    {
        foreach (PortMarketRow row in U.markets)
        {
            CollectibleItem item = null;
            if (content != null)
                content.TryGet(row.itemId, out item);
            Markets.StepPrice(row, item);
        }
    }

    // ---------------------------------------------------------------- 4. Perishables

    private void ExpireNpcPerishables(double now)
    {
        foreach (NpcTraderState npc in State.npcs)
            foreach (ItemInstance item in npc.cargo)
            {
                if (item == null || !item.HasPerished(now))
                    continue;
                CollectibleItem definition = item.Resolve(content);
                if (definition != null && definition.perishedItem != null)
                    item.BecomePerished(definition.perishedItem);
                else
                    item.perishAt = ItemInstance.NoPerish;
            }
    }

    /// <summary>Points loaded NPC cargo back at its content items (save data holds only ids).</summary>
    public void ResolveNpcCargo()
    {
        foreach (NpcTraderState npc in State.npcs)
            foreach (ItemInstance item in npc.cargo)
                item?.Resolve(content);
    }

    /// <summary>Instance ids of every item NPCs carry (kept in the ledger when it's rolled up).</summary>
    public IEnumerable<string> NpcOwnedInstanceIds()
    {
        foreach (NpcTraderState npc in State.npcs)
            foreach (ItemInstance item in npc.cargo)
                if (item != null)
                    yield return item.instanceId;
    }
}
