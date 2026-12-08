using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for wear, repairs and installing salvaged parts.</summary>
public class WearRepairTests
{
    private readonly List<Object> created = new List<Object>();
    private SpacePortDefinition port;
    private UpgradeDefinition laser1, tractor1, thrusters1, cargo2, salvagedGear;
    private ShipHullDefinition hull;
    private ShipPart landingGear;
    private RepairServiceDefinition refineryRepairs;

    [SetUp]
    public void SetUp()
    {
        port = Make<SpacePortDefinition>("port_test");
        port.portType = SpacePortDefinition.PortType.Refinery;
        port.services = SpacePortDefinition.PortServices.Upgrade | SpacePortDefinition.PortServices.Repair;

        laser1 = Part("upg_test_laser_1", UpgradeSlot.MiningLaser, 40);
        tractor1 = Part("upg_test_tractor_1", UpgradeSlot.Tractor, 40);
        thrusters1 = Part("upg_test_thrusters_1", UpgradeSlot.Thrusters, 40);
        cargo2 = Part("upg_test_cargo_2", UpgradeSlot.Cargo, 50);
        cargo2.stats.Add(new UpgradeStat(StatKeys.CargoUnits, 2));
        salvagedGear = Part("upg_test_gear_salvaged", UpgradeSlot.Thrusters, 150);
        salvagedGear.forSale = false;

        hull = Make<ShipHullDefinition>("hull_test");
        hull.baseCargoUnits = 3;
        hull.listValue = 500;
        hull.performanceFloor = 0.85f;
        hull.startingParts = new[] { laser1, tractor1, thrusters1 };

        landingGear = Make<ShipPart>("itm_test_landing_gear");
        landingGear.itemName = "Landing Gear";
        landingGear.cargoUnitsRequired = 1;
        landingGear.installsAs = salvagedGear;

        refineryRepairs = Make<RepairServiceDefinition>("rep_test_refinery");
        refineryRepairs.portType = SpacePortDefinition.PortType.Refinery;
        refineryRepairs.multiplier = 1f;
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

    private UpgradeDefinition Part(string id, UpgradeSlot slot, int cost)
    {
        var u = Make<UpgradeDefinition>(id);
        u.upgradeName = id;
        u.slot = slot;
        u.tier = 1;
        u.cost = cost;
        u.tradeInRate = 0.6f;
        return u;
    }

    private Ship MakeShip(int credits)
    {
        var go = new GameObject("TestShip");
        created.Add(go);
        var ship = go.AddComponent<Ship>();
        var so = new SerializedObject(ship);
        so.FindProperty("hull").objectReferenceValue = hull;
        so.FindProperty("startingCredits").intValue = credits;
        so.ApplyModifiedPropertiesWithoutUndo();
        return ship;
    }

    private WearRuleDefinition Rule(float hullWear, float partWear, WearRuleDefinition.PartTarget target, UpgradeSlot slot = UpgradeSlot.Tractor)
    {
        var r = Make<WearRuleDefinition>("wear_test_" + created.Count);
        r.hullWear = hullWear;
        r.partWear = partWear;
        r.partTarget = target;
        r.slot = slot;
        r.scalesWith = WearRuleDefinition.Scale.ImpactSpeed;
        r.minImpactSpeed = 3f;
        return r;
    }

    // ---------------------------------------------------------------- wear

    [Test]
    public void Bump_WearsHullAndOnePart_ScaledBySpeedOverTheMinimum()
    {
        Ship ship = MakeShip(0);
        WearRuleDefinition bump = Rule(2f, 1f, WearRuleDefinition.PartTarget.Slot, UpgradeSlot.Tractor);

        Assert.AreEqual(0f, bump.ScaleFor(2.5f), "slow bumps do nothing");
        ship.TakeWear(bump, bump.ScaleFor(8f)); // 5 over the minimum

        Assert.AreEqual(0.90f, ship.HullCondition, 1e-4f, "2% × 5");
        Assert.AreEqual(0.95f, ship.GetInstalledRecord(UpgradeSlot.Tractor).condition, 1e-4f, "1% × 5");
    }

    [Test]
    public void Wear_IsCutByDamageResistance_AndStopsAtZero()
    {
        Ship ship = MakeShip(0);
        tractor1.damageResistance = 0.5f;
        WearRuleDefinition bump = Rule(0f, 10f, WearRuleDefinition.PartTarget.Slot, UpgradeSlot.Tractor);

        ship.TakeWear(bump, 2f);
        Assert.AreEqual(0.9f, ship.GetInstalledRecord(UpgradeSlot.Tractor).condition, 1e-4f, "20% halved");
        ship.TakeWear(bump, 100f);
        Assert.AreEqual(0f, ship.GetInstalledRecord(UpgradeSlot.Tractor).condition, "nothing is ever destroyed: condition stops at 0");
    }

    [Test]
    public void RandomPartWear_NeverTouchesTheCargoHold()
    {
        Ship ship = MakeShip(100);
        UpgradeShop.Purchase(ship, cargo2, port, null, 0);
        WearRuleDefinition bump = Rule(0f, 1f, WearRuleDefinition.PartTarget.RandomPart);

        for (int i = 0; i < 60; i++)
            ship.TakeWear(bump, 1f);
        Assert.AreEqual(1f, ship.GetInstalledRecord(UpgradeSlot.Cargo).condition);
        Assert.AreEqual(5, ship.CargoUnitsMax);
    }

    [Test]
    public void Warnings_FireWhenConditionDropsThrough50And25()
    {
        Assert.AreEqual(0.5f, Ship.CrossedWarning(0.6f, 0.45f));
        Assert.AreEqual(0.25f, Ship.CrossedWarning(0.55f, 0.2f), "dropping through both warns about the lower one");
        Assert.AreEqual(0f, Ship.CrossedWarning(0.45f, 0.3f));
        Assert.AreEqual(0f, Ship.CrossedWarning(0.2f, 0.1f));
    }

    [Test]
    public void WornHull_SlowsTopSpeedOnlyDownToTheFloor()
    {
        Ship ship = MakeShip(0);
        Assert.AreEqual(1f, ship.HullFactor, 1e-4f);
        ship.SetHullCondition(0f);
        Assert.AreEqual(0.85f, ship.HullFactor, 1e-4f);
    }

    // ---------------------------------------------------------------- repairs

    [Test]
    public void Repair_CostsListValueTimesRatePerPercent_AndRepairsWhatTheCrewCanAfford()
    {
        Ship ship = MakeShip(30);
        ship.SetHullCondition(0.6f);
        List<RepairQuote> quotes = RepairShop.Quotes(ship, port, 0.3f, new[] { refineryRepairs });
        RepairQuote hullQuote = quotes.Find(q => q.target.isHull);

        Assert.AreEqual(1.5f, hullQuote.costPerPercent, 1e-4f, "500 × 0.3 ÷ 100");
        Assert.AreEqual(60, hullQuote.FullCost, "40% missing");

        var log = new List<ServiceLogRow>();
        Assert.AreEqual(RepairResult.PartlyRepaired, RepairShop.Repair(ship, hullQuote, port.Id, log, 5));
        Assert.AreEqual(0.8f, ship.HullCondition, 1e-4f, "30 credits buy 20%");
        Assert.AreEqual(0, ship.Credits);
        Assert.AreEqual(ServiceEvent.Repair, log[0].eventType);
        Assert.AreEqual(30, log[0].credits);
    }

    [Test]
    public void Repair_FullyRepairsWhenAffordable_AndPortTypeChangesThePrice()
    {
        Ship ship = MakeShip(100);
        ship.SetPartCondition(UpgradeSlot.MiningLaser, 0.5f);
        refineryRepairs.multiplier = 2f;
        RepairQuote laser = RepairShop.Quotes(ship, port, 0.3f, new[] { refineryRepairs }).Find(q => !q.target.isHull && q.target.slot == UpgradeSlot.MiningLaser);

        Assert.AreEqual(0.24f, laser.costPerPercent, 1e-4f, "40 × 0.3 ÷ 100 × 2");
        Assert.AreEqual(RepairResult.Repaired, RepairShop.Repair(ship, laser, port.Id, null, 0));
        Assert.AreEqual(1f, ship.GetInstalledRecord(UpgradeSlot.MiningLaser).condition, 1e-4f);
        Assert.AreEqual(100 - 12, ship.Credits);
    }

    [Test]
    public void Repair_NothingAtPortsWithoutTheRepairService()
    {
        Ship ship = MakeShip(100);
        port.services = SpacePortDefinition.PortServices.Sell;
        Assert.IsEmpty(RepairShop.Quotes(ship, port, 0.3f, null));
    }

    // ---------------------------------------------------------------- salvage

    [Test]
    public void SalvagedPart_InstallsFree_KeepingItsCondition_AndTradesInTheOldPart()
    {
        Ship ship = MakeShip(0);
        ItemInstance gear = ItemInstance.Create(landingGear, AcquisitionSource.Debris, "sys_test", 0, null, 0.55f);
        Assert.IsTrue(ship.AddCargo(gear));

        List<UpgradeShop.SalvageOffer> offers = UpgradeShop.SalvageOffers(ship, port);
        Assert.AreEqual(1, offers.Count);
        Assert.AreEqual(thrusters1, offers[0].replaces);

        var log = new List<ServiceLogRow>();
        ItemInstance removed = UpgradeShop.InstallSalvage(ship, gear.instanceId, port, 0.3f, log, 9, out int refund);

        Assert.AreEqual(gear, removed);
        Assert.IsNull(ship.State.FindCargo(gear.instanceId), "it left the hold");
        Assert.AreEqual(salvagedGear, ship.GetInstalled(UpgradeSlot.Thrusters));
        InstalledUpgrade record = ship.GetInstalledRecord(UpgradeSlot.Thrusters);
        Assert.AreEqual(0.55f, record.condition, 1e-4f);
        Assert.AreEqual(PartSource.Salvaged, record.source);
        Assert.AreEqual(45, record.tradeInBasis, "150 × 0.3");
        Assert.AreEqual(24, refund, "Thrusters 1: 40 × 0.6");
        Assert.AreEqual(24, ship.Credits);
        Assert.AreEqual(ServiceEvent.Install, log[log.Count - 1].eventType);
    }

    [Test]
    public void SalvageOnlyParts_AreNeverOfferedForSale()
    {
        Ship ship = MakeShip(1000);
        List<UpgradeOffer> offers = UpgradeShop.Offers(new[] { thrusters1, salvagedGear }, port, UpgradeShop.LookupFor(ship));
        Assert.IsFalse(offers.Exists(o => o.upgrade == salvagedGear));
    }
}
