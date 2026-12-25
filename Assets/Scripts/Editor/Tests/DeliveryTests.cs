using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for delivery contracts (step 10).</summary>
public class DeliveryTests
{
    private readonly List<Object> created = new List<Object>();
    private UniverseState universe;
    private DeliveryService deliveries;
    private SolarSystemDefinition sol;
    private SpacePortDefinition city, settlement, refinery;
    private LivingCargo cat;
    private DeliveryDefinition foundCat, boardToCity;
    private ShipHullDefinition hull;

    [SetUp]
    public void SetUp()
    {
        sol = Make<SolarSystemDefinition>("sys_test");
        city = Port("port_test_city", SpacePortDefinition.PortType.City, SpacePortDefinition.PortServices.Deliveries);
        settlement = Port("port_test_settlement", SpacePortDefinition.PortType.Settlement, SpacePortDefinition.PortServices.Deliveries);
        refinery = Port("port_test_refinery", SpacePortDefinition.PortType.Refinery, SpacePortDefinition.PortServices.Sell);

        cat = Make<LivingCargo>("itm_test_cat");
        cat.itemName = "Cat";
        cat.passengerName = "Fuego";
        cat.cargoUnitsRequired = 1;
        cat.baseValue = 80;

        foundCat = Make<DeliveryDefinition>("dlv_test_found_cat");
        foundCat.item = cat;
        foundCat.originSystem = sol;
        foundCat.source = DeliveryDefinition.Source.Found;
        foundCat.destinationPort = city;
        foundCat.baseReward = 200;
        foundCat.bonusReward = 100;
        foundCat.bonusWindowSeconds = 60f;

        boardToCity = Make<DeliveryDefinition>("dlv_test_board_city");
        boardToCity.item = cat;
        boardToCity.originSystem = sol;
        boardToCity.source = DeliveryDefinition.Source.Board;
        boardToCity.anyPortOfType = true;
        boardToCity.destinationPortType = SpacePortDefinition.PortType.City;
        boardToCity.baseReward = 120;
        boardToCity.passengerName = "Biscuit";

        hull = Make<ShipHullDefinition>("hull_test");
        hull.baseCargoUnits = 2;

        var db = ScriptableObject.CreateInstance<ContentDatabase>();
        created.Add(db);
        db.EditorSetEntries(new List<ContentDefinition> { sol, city, settlement, refinery, cat, foundCat, boardToCity, hull });

        universe = new UniverseState();
        deliveries = new DeliveryService(() => universe, db);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null)
                Object.DestroyImmediate(o);
        created.Clear();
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

    private SpacePortDefinition Port(string id, SpacePortDefinition.PortType type, SpacePortDefinition.PortServices services)
    {
        var p = Make<SpacePortDefinition>(id);
        p.system = sol;
        p.portType = type;
        p.services = services;
        p.displayName = id;
        return p;
    }

    private Ship MakeShip()
    {
        var go = new GameObject("TestShip");
        created.Add(go);
        var ship = go.AddComponent<Ship>();
        var so = new SerializedObject(ship);
        so.FindProperty("hull").objectReferenceValue = hull;
        so.ApplyModifiedPropertiesWithoutUndo();
        return ship;
    }

    private ItemInstance PickUp(Ship ship, double now)
    {
        ItemInstance item = ItemInstance.Create(cat, AcquisitionSource.Debris, sol.Id, now);
        Assert.IsTrue(ship.AddCargo(item));
        return item;
    }

    [Test]
    public void PickingUpAPassenger_StartsOneContractToTheirPort()
    {
        Ship ship = MakeShip();
        ItemInstance item = PickUp(ship, 10);

        DeliveryState first = deliveries.EnsureContract(ship, item, sol.Id, 10);
        DeliveryState again = deliveries.EnsureContract(ship, item, sol.Id, 20);

        Assert.AreSame(first, again, "asking twice doesn't start a second contract");
        Assert.AreEqual(1, universe.deliveries.Count);
        Assert.AreEqual(city.Id, first.destinationPortId);
        Assert.AreEqual(70, first.bonusUntil, 1e-6);
        Assert.AreEqual("Fuego", deliveries.NameOf(first));
    }

    [Test]
    public void ArrivingInsideTheWindow_PaysBaseAndBonus_AndLandsThePassenger()
    {
        Ship ship = MakeShip();
        ItemInstance item = PickUp(ship, 0);
        deliveries.EnsureContract(ship, item, sol.Id, 0);
        int before = ship.Credits;

        List<DeliveryResult> results = deliveries.CompleteAt(ship, city, sol.Id, 30);

        Assert.AreEqual(1, results.Count);
        Assert.AreEqual(200, results[0].reward);
        Assert.AreEqual(100, results[0].bonus);
        Assert.AreEqual(before + 300, ship.Credits);
        Assert.IsNull(ship.State.FindCargo(item.instanceId), "the passenger got off");
        Assert.AreEqual(DeliveryStatus.Delivered, universe.deliveries[0].status);
        Assert.IsFalse(deliveries.IsCarrying(ship.Id));
    }

    [Test]
    public void APassengerCanEndTheirTripElsewhere_OnlyWhenAGoalSaysSo()
    {
        Ship ship = MakeShip();
        ItemInstance item = PickUp(ship, 0);
        deliveries.EnsureContract(ship, item, sol.Id, 0);

        Assert.AreEqual(0, deliveries.CompleteAt(ship, settlement, sol.Id, 30).Count, "bound for the city, so they stay aboard");
        List<DeliveryResult> moved = deliveries.CompleteAt(ship, settlement, sol.Id, 30, s => s.itemId == cat.Id);

        Assert.AreEqual(1, moved.Count);
        Assert.AreEqual(300, moved[0].reward + moved[0].bonus, "the full fare, as if they'd reached the city");
        Assert.IsNull(ship.State.FindCargo(item.instanceId));
    }

    [Test]
    public void ArrivingLate_StillPaysTheBase_DeliveriesNeverFail()
    {
        Ship ship = MakeShip();
        ItemInstance item = PickUp(ship, 0);
        deliveries.EnsureContract(ship, item, sol.Id, 0);
        int before = ship.Credits;

        List<DeliveryResult> results = deliveries.CompleteAt(ship, city, sol.Id, 500);

        Assert.AreEqual(1, results.Count);
        Assert.AreEqual(0, results[0].bonus);
        Assert.AreEqual(before + 200, ship.Credits);
    }

    [Test]
    public void APassengerWithNoContractYet_GetsOneOnLanding()
    {
        Ship ship = MakeShip();
        PickUp(ship, 0); // e.g. cargo from a save made before step 10

        List<DeliveryResult> results = deliveries.CompleteAt(ship, city, sol.Id, 5);

        Assert.AreEqual(1, results.Count);
        Assert.AreEqual(200, results[0].reward);
    }

    [Test]
    public void LandingAtTheWrongPort_KeepsThePassengerAboard()
    {
        Ship ship = MakeShip();
        ItemInstance item = PickUp(ship, 0);

        List<DeliveryResult> results = deliveries.CompleteAt(ship, settlement, sol.Id, 5);

        Assert.AreEqual(0, results.Count);
        Assert.IsNotNull(ship.State.FindCargo(item.instanceId));
        Assert.IsTrue(deliveries.IsCarrying(ship.Id));
    }

    [Test]
    public void Board_OffersOnlyAtDeliveryPorts_AndNeverToTheSamePort()
    {
        Assert.AreEqual(0, deliveries.BoardOffers(refinery).Count, "no Deliveries service, no board");
        Assert.AreEqual(0, deliveries.BoardOffers(city).Count, "a trip to City Port isn't offered at City Port");

        List<DeliveryOffer> atSettlement = deliveries.BoardOffers(settlement);
        Assert.AreEqual(1, atSettlement.Count);
        Assert.AreEqual(city, atSettlement[0].destination);
    }

    [Test]
    public void AcceptingABoardContract_LoadsANamedPassenger_OnlyIfThereIsRoom()
    {
        Ship ship = MakeShip();
        DeliveryOffer offer = deliveries.BoardOffers(settlement)[0];

        Assert.AreEqual(DeliveryAcceptResult.Accepted, deliveries.Accept(ship, offer, sol.Id, 0, out DeliveryState state));
        Assert.AreEqual("Biscuit", deliveries.NameOf(state));
        Assert.AreEqual(60, state.bonusReward, "no bonus set = half the base");
        Assert.AreEqual(1, ship.CargoUnitsUsed);

        Assert.AreEqual(DeliveryAcceptResult.Accepted, deliveries.Accept(ship, offer, sol.Id, 0, out _));
        Assert.AreEqual(DeliveryAcceptResult.NoRoom, deliveries.Accept(ship, offer, sol.Id, 0, out _));
        Assert.AreEqual(2, universe.deliveries.Count, "a refused passenger leaves no contract behind");
    }
}
