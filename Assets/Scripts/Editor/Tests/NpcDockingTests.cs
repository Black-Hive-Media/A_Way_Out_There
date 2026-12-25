using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for trading with NPC traders while docked (step 12b).</summary>
public class NpcDockingTests
{
    private readonly List<Object> created = new List<Object>();
    private readonly List<(LedgerEvent e, string from, string to)> ledger = new List<(LedgerEvent, string, string)>();
    private DockingService docking;
    private ShipHullDefinition hull;
    private MedicalSupply bandages;
    private RefinableItem gold;
    private NpcTraderArchetype medic;
    private Ship crew;
    private NpcParty npc;
    private const float Margin = 0.25f;

    [SetUp]
    public void SetUp()
    {
        hull = Make<ShipHullDefinition>("hull_test");
        hull.baseCargoUnits = 4;
        bandages = Make<MedicalSupply>("itm_test_bandages");
        bandages.cargoUnitsRequired = 1;
        gold = Make<RefinableItem>("itm_test_gold");
        gold.cargoUnitsRequired = 1;
        medic = Make<NpcTraderArchetype>("npc_test_medic");
        medic.cargoUnits = 2;
        medic.allowedCategories = new[] { ItemCategories.Medical };

        docking = new DockingService(() => 0, (e, item, from, to, price) => ledger.Add((e, from.Id, to.Id)));
        crew = MakeShip();
        npc = new NpcParty(new NpcTraderState { id = "npc_001", name = "Doc Dash", archetypeId = medic.Id, credits = 200 }, medic, () => Vector2.zero);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null)
                Object.DestroyImmediate(o);
        created.Clear();
        ledger.Clear();
    }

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

    private Ship MakeShip()
    {
        var go = new GameObject("ship_1");
        created.Add(go);
        var ship = go.AddComponent<Ship>();
        var so = new SerializedObject(ship);
        so.FindProperty("hull").objectReferenceValue = hull;
        so.FindProperty("startingCredits").intValue = 100;
        so.ApplyModifiedPropertiesWithoutUndo();
        return ship;
    }

    private static ItemInstance Item(CollectibleItem item, int paid = 0)
    {
        ItemInstance instance = ItemInstance.Create(item, AcquisitionSource.Debris, "sys_test", 0);
        instance.purchasePrice = paid;
        return instance;
    }

    private DockingSession Dock()
    {
        docking.Request(crew, npc, out DockingSession session);
        docking.Answer(session, true);
        return session;
    }

    /// <summary>Judges at the NPC's set prices for items that would resell for this much.</summary>
    private NpcVerdict Judge(TradeOffer offer, out int counter, int resale = 100) =>
        NpcTradeJudge.Judge(offer, medic, item => offer.kind == OfferKind.Sell
            ? NpcTradeJudge.Pays(resale, Margin) : NpcTradeJudge.Asks(item, resale, Margin), out counter, out _);

    [Test]
    public void AnNpc_SellsFuelAtItsMarkup_ButNeverTakesFuel()
    {
        hull.baseFuel = 100;
        DockingSession session = Dock();
        Assert.IsTrue(crew.TrySpendFuel(50));
        int asks = NpcTradeJudge.FuelAsks(20, fuelPrice: 1f, markup: 1.5f);
        Assert.AreEqual(30, asks);

        TradeOffer cheap = docking.Propose(session, crew, OfferKind.Buy, new string[0], 10, fuel: 20);
        Assert.AreEqual(NpcVerdict.WantMore, NpcTradeJudge.Judge(cheap, medic, item => 0, out int counter, out _, asks));
        Assert.AreEqual(30, counter);
        docking.Respond(cheap, false);

        TradeOffer fair = docking.Propose(session, crew, OfferKind.Buy, new string[0], 30, fuel: 20);
        Assert.AreEqual(NpcVerdict.Accept, NpcTradeJudge.Judge(fair, medic, item => 0, out _, out _, asks));
        Assert.AreEqual(TradeResult.Done, docking.Respond(fair, true));
        Assert.AreEqual(70f, crew.Fuel, 0.001f);
        Assert.AreEqual((70, 230), (crew.Credits, npc.Credits));

        TradeOffer sell = docking.Propose(session, crew, OfferKind.Sell, new string[0], 5, fuel: 10);
        Assert.AreEqual(NpcVerdict.CantCarry, NpcTradeJudge.Judge(sell, medic, item => 0, out _, out _));
        Assert.AreEqual(TradeResult.TankFull, docking.Respond(sell, true), "an NPC has no tank to fill");
        Assert.AreEqual(70f, crew.Fuel, 0.001f);
    }

    [Test]
    public void AnNpc_BuysForAtMostItsResalePriceLessItsMargin()
    {
        DockingSession session = Dock();
        ItemInstance a = Item(bandages);
        crew.AddCargo(a);

        Assert.AreEqual(NpcVerdict.Accept, Judge(docking.Propose(session, crew, OfferKind.Sell, new[] { a.instanceId }, 80), out _));
        docking.Cancel(session.pending);

        Assert.AreEqual(NpcVerdict.PayLess, Judge(docking.Propose(session, crew, OfferKind.Sell, new[] { a.instanceId }, 81), out int counter));
        Assert.AreEqual(80, counter, "resells at 100, wants 25% on top");
    }

    [Test]
    public void AnNpc_SellsForAtLeastWhatItPaidPlusItsMargin()
    {
        DockingSession session = Dock();
        ItemInstance a = Item(bandages, paid: 40);
        npc.AddCargo(a);

        Assert.AreEqual(NpcVerdict.WantMore, Judge(docking.Propose(session, crew, OfferKind.Buy, new[] { a.instanceId }, 49), out int counter, resale: 0));
        Assert.AreEqual(50, counter);
        docking.Cancel(session.pending);
        Assert.AreEqual(NpcVerdict.Accept, Judge(docking.Propose(session, crew, OfferKind.Buy, new[] { a.instanceId }, 50), out _, resale: 0));
    }

    [Test]
    public void EveryUnitOfTheSameItem_HasTheSamePrice()
    {
        ItemInstance first = Item(bandages, paid: 53), second = Item(bandages, paid: 54), other = Item(gold, paid: 90);
        var hold = new List<ItemInstance> { first, second, other };
        System.Func<ItemInstance, int> asks = unit => NpcTradeJudge.Asks(unit, 0, Margin);

        Assert.AreEqual(68, NpcTradeJudge.SamePriceForAll(first, hold, asks));
        Assert.AreEqual(68, NpcTradeJudge.SamePriceForAll(second, hold, asks));
        Assert.AreEqual(113, NpcTradeJudge.SamePriceForAll(other, hold, asks), "other items keep their own price");
    }

    [Test]
    public void AnNpcsSetPrices_AreWhatItAccepts_AndItNeverSellsForLessThanItWouldPay()
    {
        ItemInstance free = Item(bandages, paid: 0);
        Assert.AreEqual(80, NpcTradeJudge.Pays(100, Margin));
        Assert.AreEqual(80, NpcTradeJudge.Asks(free, 100, Margin), "a gift it was given still costs what it would pay for one");

        DockingSession session = Dock();
        npc.AddCargo(free);
        Assert.AreEqual(NpcVerdict.Accept, Judge(docking.Propose(session, crew, OfferKind.Buy, new[] { free.instanceId }, 80), out _));
    }

    [Test]
    public void AnNpc_RefusesCargoItsKindDoesntCarry_EvenAsAGift()
    {
        DockingSession session = Dock();
        ItemInstance a = Item(gold);
        crew.AddCargo(a);

        TradeOffer offer = docking.Propose(session, crew, OfferKind.Gift, new[] { a.instanceId }, 0);

        Assert.AreEqual(NpcVerdict.CantCarry, NpcTradeJudge.Judge(offer, medic, item => 0, out _, out ItemInstance refused));
        Assert.AreSame(a, refused);
    }

    [Test]
    public void TradingWithAnNpc_MovesItemsAndCreditsIntoItsSavedState_AndNamesItInTheLedger()
    {
        DockingSession session = Dock();
        ItemInstance a = Item(bandages);
        crew.AddCargo(a);

        TradeOffer offer = docking.Propose(session, crew, OfferKind.Sell, new[] { a.instanceId }, 60);
        Assert.AreEqual(TradeResult.Done, docking.Respond(offer, true));

        Assert.AreEqual(140, npc.Npc.credits);
        Assert.AreEqual(160, crew.Credits);
        Assert.AreEqual("npc_001", a.shipId);
        Assert.Contains(a, npc.Npc.cargo);
        Assert.AreEqual((LedgerEvent.Traded, "ship_1", "npc_001"), ledger[0]);
    }

    [Test]
    public void AnNpcsHoldFillsUp()
    {
        DockingSession session = Dock();
        npc.AddCargo(Item(bandages));
        npc.AddCargo(Item(bandages));
        ItemInstance a = Item(bandages);
        crew.AddCargo(a);

        TradeOffer offer = docking.Propose(session, crew, OfferKind.Gift, new[] { a.instanceId }, 0);

        Assert.AreEqual(TradeResult.NoRoom, docking.Respond(offer, true));
        Assert.IsNotNull(crew.FindCargo(a.instanceId));
    }

    [Test]
    public void AnNpcCanAskACrewToDock()
    {
        Assert.AreEqual(DockRefusal.None, docking.Request(npc, crew, out DockingSession session));
        Assert.AreSame(npc, session.Npc);
        Assert.IsTrue(session.Has(crew));
    }
}
