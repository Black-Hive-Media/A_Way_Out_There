using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for ship-to-ship docking and trading (step 12a).</summary>
public class DockingTests
{
    private readonly List<Object> created = new List<Object>();
    private readonly List<(LedgerEvent e, string item, string from, string to, int price)> ledger =
        new List<(LedgerEvent, string, string, string, int)>();
    private DockingService docking;
    private ShipHullDefinition hull;
    private RefinableItem gold;
    private LivingCargo cat;
    private Ship one, two;

    [SetUp]
    public void SetUp()
    {
        hull = Make<ShipHullDefinition>("hull_test");
        hull.baseCargoUnits = 3;
        gold = Make<RefinableItem>("itm_test_gold");
        gold.cargoUnitsRequired = 1;
        cat = Make<LivingCargo>("itm_test_cat");
        cat.cargoUnitsRequired = 1;
        docking = new DockingService(() => 0, (e, item, from, to, price) => ledger.Add((e, item.itemId, from.Id, to.Id, price)));
        one = MakeShip("ship_1", 100);
        two = MakeShip("ship_2", 100);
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

    private Ship MakeShip(string id, int credits)
    {
        var go = new GameObject(id);
        created.Add(go);
        var ship = go.AddComponent<Ship>();
        var so = new SerializedObject(ship);
        so.FindProperty("hull").objectReferenceValue = hull;
        so.FindProperty("shipId").stringValue = id;
        so.FindProperty("startingCredits").intValue = credits;
        so.ApplyModifiedPropertiesWithoutUndo();
        return ship;
    }

    private ItemInstance Give(Ship ship, CollectibleItem item)
    {
        ItemInstance instance = ItemInstance.Create(item, AcquisitionSource.Debris, "sys_test", 0);
        Assert.IsTrue(ship.AddCargo(instance));
        return instance;
    }

    private DockingSession Dock()
    {
        Assert.AreEqual(DockRefusal.None, docking.Request(one, two, out DockingSession session));
        docking.Answer(session, true);
        return session;
    }

    [Test]
    public void DockingNeedsTheShipsCloseAndSlow()
    {
        var rules = new DockingRules { range = 10, maxSpeed = 3 };
        Assert.AreEqual(DockRefusal.None, DockingService.Check(rules, 8, 1, 2));
        Assert.AreEqual(DockRefusal.TooFar, DockingService.Check(rules, 12, 0, 0));
        Assert.AreEqual(DockRefusal.TooFast, DockingService.Check(rules, 5, 0, 4));
    }

    [Test]
    public void ARequest_DocksOnlyOnceApproved_AndAShipDocksWithOneShipAtATime()
    {
        Ship three = MakeShip("ship_3", 0);
        docking.Request(one, two, out DockingSession session);
        Assert.IsFalse(docking.IsDocked(one));
        Assert.AreEqual(DockRefusal.AlreadyDocked, docking.Request(three, two, out _));

        docking.Answer(session, true);
        Assert.IsTrue(docking.IsDocked(one) && docking.IsDocked(two));

        docking.End(session);
        Assert.IsFalse(docking.IsDocked(two));
        Assert.AreEqual(DockRefusal.None, docking.Request(three, two, out _));
    }

    [Test]
    public void ADeclinedRequest_LeavesBothShipsFree()
    {
        docking.Request(one, two, out DockingSession session);
        docking.Answer(session, false);

        Assert.AreEqual(DockStatus.Declined, session.status);
        Assert.IsNull(docking.SessionOf(one));
        Assert.IsNull(docking.SessionOf(two));
    }

    [Test]
    public void Fuel_SellsForCredits_ButNeverTakesTheGiverBelowItsReserve_OrOverfillsATank()
    {
        hull.baseFuel = 100;
        var withReserve = new DockingService(() => 0, (e, item, from, to, price) => ledger.Add((e, item.itemId, from.Id, to.Id, price)), () => 0.15f);
        withReserve.Request(one, two, out DockingSession session);
        withReserve.Answer(session, true);
        Assert.IsTrue(two.TrySpendFuel(60));
        Assert.AreEqual(85f, withReserve.FuelToSpare(one), 0.001f, "15% of a 100 tank stays aboard");
        Assert.AreEqual(60f, DockingService.FuelRoom(two), 0.001f);

        TradeOffer tooMuch = withReserve.Propose(session, one, OfferKind.Sell, new string[0], 10, fuel: 90);
        Assert.AreEqual(TradeResult.NotEnoughFuel, withReserve.Respond(tooMuch, true));
        Assert.AreEqual(100f, one.Fuel, 0.001f, "nothing moved");

        TradeOffer sale = withReserve.Propose(session, one, OfferKind.Sell, new string[0], 50, fuel: 50);
        Assert.AreEqual(TradeResult.Done, withReserve.Respond(sale, true));
        Assert.AreEqual(50f, one.Fuel, 0.001f);
        Assert.AreEqual(90f, two.Fuel, 0.001f);
        Assert.AreEqual((150, 50), (one.Credits, two.Credits));
        Assert.AreEqual(0, ledger.Count, "fuel isn't an item, so no ledger rows");

        TradeOffer gift = withReserve.Propose(session, one, OfferKind.Gift, new string[0], 0, fuel: 20);
        Assert.AreEqual(TradeResult.TankFull, withReserve.Respond(gift, true), "two has room for 10");
        Assert.AreEqual(50f, one.Fuel, 0.001f);
    }

    [Test]
    public void AcceptingASale_MovesTheItemsAndTheCredits_AndWritesTradedRows()
    {
        DockingSession session = Dock();
        ItemInstance a = Give(one, gold), b = Give(one, gold);

        TradeOffer offer = docking.Propose(session, one, OfferKind.Sell, new[] { a.instanceId, b.instanceId }, 25);

        Assert.AreEqual(TradeResult.Done, docking.Respond(offer, true));
        Assert.AreEqual(0, one.CargoUnitsUsed);
        Assert.AreEqual(2, two.CargoUnitsUsed);
        Assert.AreEqual(125, one.Credits);
        Assert.AreEqual(75, two.Credits);
        Assert.AreEqual(2, ledger.Count);
        Assert.AreEqual(LedgerEvent.Traded, ledger[0].e);
        Assert.AreEqual(13 + 12, ledger[0].price + ledger[1].price, "the price is split across the items");
        Assert.AreEqual(("ship_1", "ship_2"), (ledger[0].from, ledger[0].to));
    }

    [Test]
    public void ABuyOffer_TakesTheOtherShipsItems_ForTheProposersCredits()
    {
        DockingSession session = Dock();
        ItemInstance a = Give(two, gold);

        TradeOffer offer = docking.Propose(session, one, OfferKind.Buy, new[] { a.instanceId }, 40);
        docking.Respond(offer, true);

        Assert.IsNotNull(one.FindCargo(a.instanceId));
        Assert.AreEqual(60, one.Credits);
        Assert.AreEqual(140, two.Credits);
    }

    [Test]
    public void AGift_GivesItemsAndCredits_ForNothing()
    {
        DockingSession session = Dock();
        ItemInstance a = Give(one, gold);

        TradeOffer offer = docking.Propose(session, one, OfferKind.Gift, new[] { a.instanceId }, 10);
        docking.Respond(offer, true);

        Assert.IsNotNull(two.FindCargo(a.instanceId));
        Assert.AreEqual(90, one.Credits);
        Assert.AreEqual(110, two.Credits);
        Assert.AreEqual(LedgerEvent.Gifted, ledger[0].e);
        Assert.AreEqual(0, ledger[0].price);
    }

    [Test]
    public void AnOfferThatNoLongerFits_MovesNothing()
    {
        DockingSession session = Dock();
        ItemInstance a = Give(one, gold);
        Give(two, gold); Give(two, gold); Give(two, gold); // two's hold is full

        TradeOffer offer = docking.Propose(session, one, OfferKind.Sell, new[] { a.instanceId }, 5);

        Assert.AreEqual(TradeResult.NoRoom, docking.Respond(offer, true));
        Assert.IsNotNull(one.FindCargo(a.instanceId));
        Assert.AreEqual(100, two.Credits);
        Assert.AreEqual(OfferStatus.Declined, offer.status);
        Assert.IsNull(session.pending, "a new offer can be sent");
    }

    [Test]
    public void AnOfferTheBuyerCantAfford_MovesNothing()
    {
        DockingSession session = Dock();
        ItemInstance a = Give(one, gold);

        TradeOffer offer = docking.Propose(session, one, OfferKind.Sell, new[] { a.instanceId }, 500);

        Assert.AreEqual(TradeResult.NotEnoughCredits, docking.Respond(offer, true));
        Assert.IsNotNull(one.FindCargo(a.instanceId));
    }

    [Test]
    public void PassengersCantBeTraded()
    {
        DockingSession session = Dock();
        ItemInstance fuego = Give(one, cat);

        TradeOffer offer = docking.Propose(session, one, OfferKind.Gift, new[] { fuego.instanceId }, 0);

        Assert.AreEqual(TradeResult.ItemGone, docking.Respond(offer, true));
        Assert.IsNotNull(one.FindCargo(fuego.instanceId));
    }

    [Test]
    public void OneOfferWaitsAtATime_AndEmptyOffersArentSent()
    {
        DockingSession session = Dock();
        ItemInstance a = Give(one, gold);

        Assert.IsNull(docking.Propose(session, one, OfferKind.Sell, new string[0], 10), "nothing to sell");
        Assert.IsNull(docking.Propose(session, one, OfferKind.Gift, new string[0], 0), "an empty gift");
        TradeOffer first = docking.Propose(session, one, OfferKind.Sell, new[] { a.instanceId }, 10);
        Assert.IsNotNull(first);
        Assert.IsNull(docking.Propose(session, two, OfferKind.Gift, new string[0], 5));

        docking.Cancel(first);
        Assert.IsNotNull(docking.Propose(session, two, OfferKind.Gift, new string[0], 5));
    }

    [Test]
    public void Undocking_CancelsTheWaitingOffer()
    {
        DockingSession session = Dock();
        TradeOffer offer = docking.Propose(session, one, OfferKind.Gift, new string[0], 5);

        docking.End(session);

        Assert.AreEqual(OfferStatus.Cancelled, offer.status);
        Assert.AreEqual(TradeResult.Declined, docking.Respond(offer, true));
        Assert.AreEqual(100, two.Credits);
    }
}
