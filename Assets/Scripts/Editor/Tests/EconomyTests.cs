using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for the economy tick, NPC traders, market events and perishables.</summary>
public class EconomyTests
{
    private readonly List<Object> created = new List<Object>();
    private EconomySettings settings;
    private UniverseState universe;
    private SolarSystemDefinition sol;
    private SpacePortDefinition cheapPort;
    private SpacePortDefinition dearPort;
    private MedicalSupply bandages;

    [SetUp]
    public void SetUp()
    {
        settings = EconomySettings.CreateDefaults();
        created.Add(settings);
        universe = new UniverseState { seed = 12345 };

        sol = Make<SolarSystemDefinition>("sys_test");
        cheapPort = Port("port_cheap", new Vector2(0, 0));
        dearPort = Port("port_dear", new Vector2(100, 0));
        bandages = Make<MedicalSupply>("itm_test_bandages");
        bandages.itemName = "Bandages";
        bandages.baseValue = 80;
        bandages.cargoUnitsRequired = 1;
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null)
                Object.DestroyImmediate(o);
        created.Clear();
    }

    // ---------------------------------------------------------------- helpers

    private T Make<T>(string id) where T : ContentDefinition
    {
        var asset = ScriptableObject.CreateInstance<T>();
        asset.name = id;
        var so = new SerializedObject(asset);
        so.FindProperty(ContentDefinition.IdFieldName).stringValue = id;
        so.ApplyModifiedPropertiesWithoutUndo();
        created.Add(asset);
        return asset;
    }

    private SpacePortDefinition Port(string id, Vector2 position)
    {
        var port = Make<SpacePortDefinition>(id);
        port.system = sol;
        port.position = position;
        port.services = SpacePortDefinition.PortServices.Sell | SpacePortDefinition.PortServices.Buy;
        return port;
    }

    private PortDemandDefinition Demand(SpacePortDefinition port, CollectibleItem item, float mult, int target, float production = 0, float consumption = 0)
    {
        var d = Make<PortDemandDefinition>($"dem_{port.Id}_{item.Id}");
        d.port = port;
        d.item = item;
        d.priceMultiplier = mult;
        d.targetStock = target;
        d.productionPerHour = production;
        d.consumptionPerHour = consumption;
        return d;
    }

    private NpcTraderArchetype Archetype(int population = 1, int credits = 2000)
    {
        var a = Make<NpcTraderArchetype>("npc_test");
        a.displayName = "Tester";
        a.namePool = new[] { "Testy" };
        a.cargoUnits = 20;
        a.speed = 10;
        a.population = population;
        a.startingCredits = credits;
        return a;
    }

    private EconomySimulation Simulation(params ContentDefinition[] content)
    {
        var db = ScriptableObject.CreateInstance<ContentDatabase>();
        var entries = new List<ContentDefinition> { sol, cheapPort, dearPort, bandages };
        entries.AddRange(content);
        db.EditorSetEntries(entries);
        created.Add(db);
        var markets = new MarketService(() => universe, db, settings);
        return new EconomySimulation(() => universe, db, markets);
    }

    /// <summary>Runs ticks the way GameSession does: the sim clock moves, then the tick runs.</summary>
    private void Ticks(EconomySimulation sim, int count)
    {
        for (int i = 0; i < count; i++)
        {
            universe.clock.seconds += settings.tickSeconds;
            sim.RunTick(universe.clock.seconds);
        }
    }

    // ---------------------------------------------------------------- tick

    [Test]
    public void Tick_ProducesAndConsumes_AndClampsStock()
    {
        var gold = Make<RefinableItem>("itm_test_gold");
        gold.baseValue = 40;
        // 360 an hour = 1 unit per 10 s tick.
        EconomySimulation sim = Simulation(gold, Demand(cheapPort, bandages, 1, 10, production: 360), Demand(dearPort, bandages, 1, 10, consumption: 720));
        sim.Markets.GetRow(cheapPort.Id, bandages);
        sim.Markets.GetRow(dearPort.Id, bandages);

        Ticks(sim, 3);
        Assert.AreEqual(13f, sim.Markets.PeekRow(cheapPort.Id, bandages.Id).stock, 0.001f);
        Assert.AreEqual(4f, sim.Markets.PeekRow(dearPort.Id, bandages.Id).stock, 0.001f);

        Ticks(sim, 100);
        Assert.AreEqual(40f, sim.Markets.PeekRow(cheapPort.Id, bandages.Id).stock, 0.001f, "stops at max stock (4 × target)");
        Assert.AreEqual(0f, sim.Markets.PeekRow(dearPort.Id, bandages.Id).stock, "never below 0");
        Assert.IsNull(sim.Markets.PeekRow(cheapPort.Id, gold.Id), "items without a demand row don't produce");
    }

    [Test]
    public void PriceStep_LimitsDrift_ButTradesRepriceAtOnce()
    {
        EconomySimulation sim = Simulation(Demand(cheapPort, bandages, 1, 20));
        MarketService m = sim.Markets;
        PortMarketRow row = m.GetRow(cheapPort.Id, bandages);
        Assert.AreEqual(80f, m.MidPrice(cheapPort.Id, bandages), 0.01f);

        row.stock = 5f; // a big stock drop (like production or NPCs would cause)
        float raw = m.RawMidPrice(cheapPort.Id, bandages);
        Assert.Greater(raw, 120f);
        Assert.AreEqual(80f, m.MidPrice(cheapPort.Id, bandages), 0.01f, "shown price waits for the tick");

        Ticks(sim, 1);
        Assert.AreEqual(84f, m.MidPrice(cheapPort.Id, bandages), 0.01f, "moves at most 5% of base value per tick");
        Ticks(sim, 100);
        Assert.AreEqual(raw, m.MidPrice(cheapPort.Id, bandages), 0.01f, "reaches the stock-based price");

        float before = m.MidPrice(cheapPort.Id, bandages);
        m.RecordSale(cheapPort.Id, new ItemInstance { instanceId = "s1", itemId = bandages.Id }, "ship_1");
        float expected = before + (m.RawMidPrice(cheapPort.Id, bandages) - raw);
        Assert.AreEqual(expected, m.MidPrice(cheapPort.Id, bandages), 0.01f, "a sale moves the price straight away");
        Assert.Less(m.MidPrice(cheapPort.Id, bandages), before);
    }

    // ---------------------------------------------------------------- events

    [Test]
    public void MarketEvent_MultipliesPrices_EndsOnTime_AndCoolsDown()
    {
        var flu = Make<MarketEventDefinition>("evt_test_flu");
        flu.displayName = "Flu";
        flu.port = dearPort;
        flu.categoryId = ItemCategories.Medical;
        flu.priceMultiplier = 2f;
        flu.durationSeconds = 30;
        flu.cooldownSeconds = 100;
        flu.chancePerHour = 0; // by hand only
        EconomySimulation sim = Simulation(flu, Demand(dearPort, bandages, 1, 20), Demand(cheapPort, bandages, 1, 20));

        Assert.AreEqual(80f, sim.Markets.RawMidPrice(dearPort.Id, bandages), 0.01f);
        Assert.IsTrue(sim.StartEvent(flu.Id, universe.clock.seconds));
        Assert.IsFalse(sim.StartEvent(flu.Id, universe.clock.seconds), "already running");
        Assert.AreEqual(160f, sim.Markets.RawMidPrice(dearPort.Id, bandages), 0.01f);
        Assert.AreEqual(80f, sim.Markets.RawMidPrice(cheapPort.Id, bandages), 0.01f, "other ports aren't affected");
        CollectionAssert.AreEqual(new[] { flu }, sim.ActiveEventsAt(dearPort));
        Assert.IsEmpty(sim.ActiveEventsAt(cheapPort));

        Ticks(sim, 3);
        Assert.IsFalse(sim.IsActive(flu.Id), "ended after its 30 s");
        Assert.AreEqual(80f, sim.Markets.RawMidPrice(dearPort.Id, bandages), 0.01f);

        flu.chancePerHour = 1e9f; // would start every tick, but it's cooling down until 130 s
        Ticks(sim, 5);
        Assert.AreEqual(80, universe.clock.seconds);
        Assert.IsFalse(sim.IsActive(flu.Id), "cooldown holds it off");
        Ticks(sim, 5);
        Assert.IsTrue(sim.IsActive(flu.Id), "starts again once the cooldown is over (130 s)");
    }

    // ---------------------------------------------------------------- NPCs

    [Test]
    public void Npc_BuysWhereCheap_SellsWhereDear_WithinTheCaps()
    {
        EconomySimulation sim = Simulation(Archetype(), Demand(cheapPort, bandages, 0.5f, 40), Demand(dearPort, bandages, 2f, 40));
        Ticks(sim, 200);

        Assert.AreEqual(1, sim.State.npcs.Count, "keeps its population of 1");
        NpcTraderState npc = sim.State.npcs[0];
        Assert.AreEqual("npc_001", npc.id);
        Assert.AreEqual("Testy", npc.name);

        List<LedgerRow> rows = universe.ledger.rows.Where(r => r.npcId == npc.id).ToList();
        List<LedgerRow> bought = rows.Where(r => r.eventType == LedgerEvent.Bought).ToList();
        List<LedgerRow> sold = rows.Where(r => r.eventType == LedgerEvent.Sold).ToList();
        Assert.IsNotEmpty(bought);
        Assert.IsNotEmpty(sold);
        Assert.IsTrue(bought.All(r => r.portId == cheapPort.Id), "buys only where it's cheap");
        Assert.IsTrue(sold.All(r => r.portId == dearPort.Id), "sells only where it pays");
        Assert.Greater(sold.Average(r => r.price), bought.Average(r => r.price) * 1.15f, "at least the profit margin");

        foreach (IGrouping<double, LedgerRow> visit in bought.GroupBy(r => r.simTime))
            Assert.LessOrEqual(visit.Count(), settings.npcMaxUnitsPerTrade, "max units per trade");
        Assert.LessOrEqual(npc.credits, settings.npcMaxCredits);
        Assert.IsTrue(npc.cargo.All(i => i.shipId == npc.id && i.purchasedPortId == cheapPort.Id));
    }

    [Test]
    public void Npc_RespectsShareOfStock_AndPopulationCaps()
    {
        settings.maxNpcsTotal = 2;
        EconomySimulation sim = Simulation(Archetype(population: 5, credits: 100000), Demand(cheapPort, bandages, 0.5f, 8), Demand(dearPort, bandages, 2f, 40));
        Ticks(sim, 1);
        Assert.AreEqual(1, sim.State.npcs.Count, "one new trader per tick");
        Ticks(sim, 50);
        Assert.AreEqual(2, sim.State.npcs.Count, "max NPCs total");

        foreach (IGrouping<(double, string), LedgerRow> visit in universe.ledger.rows
                     .Where(r => r.eventType == LedgerEvent.Bought && r.portId == cheapPort.Id)
                     .GroupBy(r => (r.simTime, r.npcId)))
            Assert.LessOrEqual(visit.Count(), 2, "25% of a stock of 8");
    }

    [Test]
    public void SameSeed_ReplaysTheSameWay()
    {
        var flu = Make<MarketEventDefinition>("evt_test_random");
        flu.port = dearPort;
        flu.chancePerHour = 20;
        flu.durationSeconds = 60;
        flu.cooldownSeconds = 60;
        ContentDefinition[] content = { Archetype(population: 3), flu, Demand(cheapPort, bandages, 0.5f, 40, production: 100), Demand(dearPort, bandages, 2f, 40, consumption: 100) };

        string Run()
        {
            universe = new UniverseState { seed = 777 };
            EconomySimulation sim = Simulation(content);
            Ticks(sim, 300);
            var sb = new System.Text.StringBuilder();
            foreach (NpcTraderState n in sim.State.npcs)
                sb.Append($"{n.id}:{n.name}:{n.credits}:{n.cargo.Count}:{n.destinationPortId}:{n.arriveAt};");
            foreach (PortMarketRow r in universe.markets)
                sb.Append($"{r.portId}:{r.itemId}:{r.stock:0.###}:{r.mid:0.###};");
            sb.Append(universe.economy.eventCooldowns.Count).Append(universe.economy.activeEvents.Count).Append(universe.ledger.rows.Count);
            return sb.ToString();
        }

        Assert.AreEqual(Run(), Run());
    }

    [Test]
    public void TravelTime_IsDistanceOverSpeed_WithAMinimum()
    {
        EconomySimulation sim = Simulation();
        Assert.AreEqual(100f, sim.Distance(cheapPort, dearPort), 0.001f);
        Assert.AreEqual(20f, sim.TravelSeconds(cheapPort, dearPort, 5f), 0.001f);
        Assert.AreEqual(settings.npcMinTravelSeconds, sim.TravelSeconds(cheapPort, dearPort, 1000f), 0.001f);

        var far = Make<SolarSystemDefinition>("sys_far");
        far.mapPosition = new Vector2(3, 4); // 5 map units from sys_test at (0, 0)
        SpacePortDefinition away = Port("port_away", new Vector2(0, 10));
        away.system = far;
        Assert.AreEqual(5 * settings.systemDistanceScale + 0 + 10, sim.Distance(cheapPort, away), 0.001f);
    }

    // ---------------------------------------------------------------- perishables

    [Test]
    public void Perishables_GoOff_IntoTheirPerishedItem()
    {
        var expired = Make<SpoiledGoods>("itm_test_expired");
        expired.baseValue = 5;
        bandages.perishSeconds = 100;
        bandages.perishedItem = expired;

        ItemInstance item = ItemInstance.Create(bandages, AcquisitionSource.Bought, "sys_test", 50);
        Assert.AreEqual(150, item.perishAt);
        Assert.IsFalse(item.HasPerished(149));
        Assert.IsTrue(item.HasPerished(150));

        item.purchasedPortId = cheapPort.Id;
        item.purchasePrice = 88;
        string id = item.instanceId;
        item.BecomePerished(expired);
        Assert.AreEqual(id, item.instanceId, "same physical item");
        Assert.AreEqual(expired.Id, item.itemId);
        Assert.AreSame(expired, item.Definition);
        Assert.IsFalse(item.Perishes, "it doesn't perish twice");
        Assert.AreEqual(88, item.purchasePrice, "the buyback rule still applies");
        Assert.AreEqual(ItemCategories.Spoiled, expired.CategoryId);

        var gold = Make<RefinableItem>("itm_test_gold");
        Assert.IsFalse(ItemInstance.Create(gold, AcquisitionSource.Mined, "sys_test", 0).Perishes, "non-perishables never perish");

        // NPC cargo goes off on the tick too.
        EconomySimulation sim = Simulation(expired, Archetype(population: 0));
        var npc = new NpcTraderState { id = "npc_900", archetypeId = "npc_test", arriveAt = 1e9 };
        npc.cargo.Add(ItemInstance.Create(bandages, AcquisitionSource.Bought, "sys_test", 0));
        sim.State.npcs.Add(npc);
        Ticks(sim, 11);
        Assert.AreEqual(expired.Id, npc.cargo[0].itemId);
    }

    // ---------------------------------------------------------------- save and ledger

    [Test]
    public void EconomyState_IsSaved_AndOldSavesGetAFreshOne()
    {
        universe.economy.tickCount = 42;
        universe.economy.nextTickAt = 430;
        universe.economy.nextNpcNumber = 4;
        var npc = new NpcTraderState { id = "npc_003", archetypeId = "npc_hauler", name = "Slow Moe", credits = 900, originPortId = "port_city", destinationPortId = "port_refinery", departedAt = 400, arriveAt = 460 };
        npc.cargo.Add(new ItemInstance { instanceId = "n1", itemId = "itm_gold", shipId = "npc_003", source = AcquisitionSource.Bought, purchasePrice = 30 });
        TimedEntry.Set(npc.cooldowns, "port_city", 520);
        universe.economy.npcs.Add(npc);
        universe.economy.activeEvents.Add(new ActiveMarketEvent { eventId = "evt_x", startedAt = 100, endsAt = 700 });
        universe.markets.Add(new PortMarketRow { portId = "port_city", itemId = "itm_gold", stock = 12, mid = 41.5f, lastPrice = 37 });

        SaveData back = SaveJson.Deserialize(SaveJson.Serialize(new SaveData { universe = universe }));
        Assert.AreEqual(12345, back.universe.seed);
        Assert.AreEqual(42, back.universe.economy.tickCount);
        Assert.AreEqual(430, back.universe.economy.nextTickAt);
        NpcTraderState n = back.universe.economy.npcs[0];
        Assert.AreEqual("Slow Moe", n.name);
        Assert.AreEqual(460, n.arriveAt);
        Assert.AreEqual("itm_gold", n.cargo[0].itemId);
        Assert.AreEqual(520, TimedEntry.Get(n.cooldowns, "port_city"));
        Assert.AreEqual("evt_x", back.universe.economy.activeEvents[0].eventId);
        Assert.AreEqual(41.5f, back.universe.markets[0].mid);

        SaveData old = SaveJson.Deserialize("{\"schemaVersion\":1,\"universe\":{\"clock\":{\"seconds\":3},\"markets\":[{\"portId\":\"p\",\"itemId\":\"i\",\"stock\":5,\"lastPrice\":9}]},\"ships\":[]}");
        Assert.IsNotNull(old.universe.economy);
        Assert.IsEmpty(old.universe.economy.npcs);
        Assert.AreEqual(0, old.universe.seed, "set by the game on load");
        Assert.AreEqual(0f, old.universe.markets[0].mid, "uses the formula until the first tick");
    }

    [Test]
    public void Ledger_RollUp_LeavesNpcTradesOutOfTheTotals()
    {
        var ledger = new ItemLedger();
        ledger.Record(LedgerEvent.Sold, "p1", "itm_gold", 1, fromShipId: "ship_1", portId: "port_refinery", price: 50);
        ledger.Record(LedgerEvent.Sold, "n1", "itm_gold", 2, portId: "port_refinery", price: 999).npcId = "npc_001";
        ledger.Record(LedgerEvent.Bought, "n2", "itm_gold", 3, portId: "port_city", price: 30).npcId = "npc_001";
        var totals = new List<ItemHistoryTotals>();
        Assert.AreEqual(2, ledger.RollUp(new HashSet<string> { "n2" }, totals), "n2 is still aboard the NPC");
        Assert.AreEqual(1, totals.Count);
        Assert.AreEqual(1, totals[0].countSold);
        Assert.AreEqual(50, totals[0].totalEarned, "the NPC's sale isn't the crew's");
        Assert.AreEqual(1, ledger.rows.Count);
    }

    // ---------------------------------------------------------------- Shuttles (NPC deliveries)

    [Test]
    public void Shuttle_CarriesBoardPassengersToTheirPorts_AndNeverTrades()
    {
        NpcTraderArchetype shuttle = Archetype(population: 2, credits: 100);
        shuttle.role = NpcRole.Shuttle;
        shuttle.cargoUnits = 2;
        var person = Make<LivingCargo>("itm_test_person");
        DeliveryDefinition pip = Contract("dlv_test_pip", person, "Pip", 100);
        DeliveryDefinition mo = Contract("dlv_test_mo", person, "Mo", 60);
        EconomySimulation sim = Simulation(shuttle, person, pip, mo,
            Demand(cheapPort, bandages, 0.5f, 40), Demand(dearPort, bandages, 2f, 40));
        sim.BoardOffers = port => port == cheapPort
            ? new List<DeliveryOffer> { new DeliveryOffer { delivery = pip, destination = dearPort } }
            : new List<DeliveryOffer> { new DeliveryOffer { delivery = mo, destination = cheapPort } };
        var delivered = new List<(string name, string port)>();
        sim.PassengerDelivered += (npc, passenger, port) => delivered.Add((passenger.name, port.Id));

        for (int i = 0; i < 200; i++)
        {
            Ticks(sim, 1);
            Assert.LessOrEqual(sim.State.npcs.Sum(n => n.passengers.Count(p => p.deliveryId == pip.Id)), 1, "Pip rides one shuttle at a time");
        }

        Assert.AreEqual(2, sim.State.npcs.Count);
        Assert.IsTrue(delivered.Contains(("Pip", dearPort.Id)), "Pip gets off at the port they were going to");
        Assert.IsTrue(delivered.Contains(("Mo", cheapPort.Id)));
        Assert.IsFalse(delivered.Any(d => (d.name == "Pip" && d.port != dearPort.Id) || (d.name == "Mo" && d.port != cheapPort.Id)));
        Assert.IsEmpty(universe.ledger.rows, "a shuttle never buys or sells goods");
        Assert.IsTrue(sim.State.npcs.All(n => n.cargo.Count == 0));
        Assert.Greater(sim.State.npcs.Sum(n => n.credits), 200, "paid each passenger's base reward");
    }

    private DeliveryDefinition Contract(string id, CollectibleItem item, string name, int reward)
    {
        var d = Make<DeliveryDefinition>(id);
        d.item = item;
        d.source = DeliveryDefinition.Source.Board;
        d.passengerName = name;
        d.baseReward = reward;
        return d;
    }
}
