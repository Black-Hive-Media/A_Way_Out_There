using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for upgrades: trade-in, performance loss, store offers and buying.</summary>
public class UpgradeTests
{
    private readonly List<Object> created = new List<Object>();
    private SolarSystemDefinition sol;
    private SpacePortDefinition port;
    private UpgradeDefinition laser1, laser2, laser3, cargo2, tractor1;
    private ShipHullDefinition hull;

    [SetUp]
    public void SetUp()
    {
        sol = Make<SolarSystemDefinition>("sys_test");
        port = Make<SpacePortDefinition>("port_test");
        port.system = sol;
        port.services = SpacePortDefinition.PortServices.Upgrade;

        laser1 = Part("upg_test_laser_1", UpgradeSlot.MiningLaser, 1, 40, null, (StatKeys.MiningSpeed, 1f));
        laser2 = Part("upg_test_laser_2", UpgradeSlot.MiningLaser, 2, 100, laser1, (StatKeys.MiningSpeed, 1.5f));
        laser3 = Part("upg_test_laser_3", UpgradeSlot.MiningLaser, 3, 300, laser2, (StatKeys.MiningSpeed, 2f));
        cargo2 = Part("upg_test_cargo_2", UpgradeSlot.Cargo, 2, 50, null, (StatKeys.CargoUnits, 2f));
        cargo2.performanceFloor = 1f;
        tractor1 = Part("upg_test_tractor_1", UpgradeSlot.Tractor, 1, 40, null, (StatKeys.TractorPullSpeed, 2f));

        hull = Make<ShipHullDefinition>("hull_test");
        hull.baseCargoUnits = 3;
        hull.startingParts = new[] { laser1, tractor1 };
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o is GameObject go)
                Object.DestroyImmediate(go);
            else if (o != null)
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

    private UpgradeDefinition Part(string id, UpgradeSlot slot, int tier, int cost, UpgradeDefinition prerequisite, params (string key, float value)[] stats)
    {
        var u = Make<UpgradeDefinition>(id);
        u.upgradeName = id;
        u.slot = slot;
        u.tier = tier;
        u.cost = cost;
        u.prerequisite = prerequisite;
        u.tradeInRate = 0.6f;
        foreach (var (key, value) in stats)
            u.stats.Add(new UpgradeStat(key, value));
        return u;
    }

    /// <summary>A ship with the test hull (Awake doesn't run in Edit Mode; starting parts install on first use).</summary>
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

    // ---------------------------------------------------------------- formulas

    [Test]
    public void TradeIn_MatchesDesignExample()
    {
        // Design: a laser bought for 1,000 at 80% condition with a 60% rate returns 480 credits.
        Assert.AreEqual(480, UpgradeMath.TradeIn(1000, 0.6f, 0.8f));
        Assert.AreEqual(0, UpgradeMath.TradeIn(0, 0.6f, 1f));
    }

    [Test]
    public void Effective_ScalesBetweenFloorAndFull()
    {
        Assert.AreEqual(2f, UpgradeMath.Effective(2f, 0.85f, 1f, false), 1e-5f);
        Assert.AreEqual(1.7f, UpgradeMath.Effective(2f, 0.85f, 0f, false), 1e-5f);
        // Lower is better (heat): wear makes it bigger, not smaller.
        Assert.Greater(UpgradeMath.Effective(10f, 0.85f, 0f, true), 10f);
    }

    [Test]
    public void IsSoldIn_EmptyListMeansEverywhere_ElseIndustryMustMatch()
    {
        Assert.IsTrue(laser2.IsSoldIn(sol));
        var mining = Make<IndustryDefinition>("ind_test_mining");
        laser2.soldInIndustries = new[] { mining };
        Assert.IsFalse(laser2.IsSoldIn(sol));
        sol.secondaryIndustry = mining;
        Assert.IsTrue(laser2.IsSoldIn(sol));
    }

    // ---------------------------------------------------------------- store

    [Test]
    public void NewShip_HasHullStartingParts_AndBaseHold()
    {
        Ship ship = MakeShip(0);
        Assert.AreEqual(laser1, ship.GetInstalled(UpgradeSlot.MiningLaser));
        Assert.AreEqual(tractor1, ship.GetInstalled(UpgradeSlot.Tractor));
        Assert.IsNull(ship.GetInstalled(UpgradeSlot.Cargo));
        Assert.AreEqual(PartSource.Starting, ship.GetInstalledRecord(UpgradeSlot.MiningLaser).source);
        Assert.AreEqual(40, ship.GetInstalledRecord(UpgradeSlot.MiningLaser).tradeInBasis);
    }

    [Test]
    public void Offers_ShowInstalled_NextAvailable_AndLockedTier()
    {
        Ship ship = MakeShip(0);
        var all = new[] { laser1, laser2, laser3, cargo2, tractor1 };
        List<UpgradeOffer> offers = UpgradeShop.Offers(all, port, UpgradeShop.LookupFor(ship));

        UpgradeOffer Find(UpgradeDefinition u) => offers.Find(o => o.upgrade == u);
        Assert.AreEqual(UpgradeOfferState.Installed, Find(laser1).state);
        Assert.AreEqual(UpgradeOfferState.Available, Find(laser2).state);
        Assert.AreEqual(UpgradeOfferState.NeedsPrerequisite, Find(laser3).state);
        Assert.AreEqual(UpgradeOfferState.Available, Find(cargo2).state);
        Assert.AreEqual(24, Find(laser2).tradeIn); // 40 × 0.6 × 100%
        Assert.AreEqual(76, Find(laser2).NetPrice);
    }

    [Test]
    public void ShipyardOnlyPart_ShowsAsElsewhere_AtOtherPorts_AndSellsAtAShipyard()
    {
        Ship ship = MakeShip(1000);
        laser2.soldAtPortTypes = new[] { SpacePortDefinition.PortType.Shipyard };
        port.portType = SpacePortDefinition.PortType.Refinery;

        List<UpgradeOffer> offers = UpgradeShop.Offers(new[] { laser1, laser2 }, port, UpgradeShop.LookupFor(ship));
        Assert.AreEqual(UpgradeOfferState.SoldElsewhere, offers.Find(o => o.upgrade == laser2).state);
        Assert.AreEqual(UpgradePurchaseResult.NotSoldHere, UpgradeShop.Purchase(ship, laser2, port, null, 0));
        Assert.AreEqual(laser1, ship.GetInstalled(UpgradeSlot.MiningLaser));

        port.portType = SpacePortDefinition.PortType.Shipyard;
        Assert.AreEqual(UpgradePurchaseResult.Installed, UpgradeShop.Purchase(ship, laser2, port, null, 0));
        Assert.AreEqual(laser2, ship.GetInstalled(UpgradeSlot.MiningLaser));
    }

    [Test]
    public void ShipyardOnlyPart_IsStillHidden_WherePortsSellNoUpgrades()
    {
        Ship ship = MakeShip(0);
        laser2.soldAtPortTypes = new[] { SpacePortDefinition.PortType.Shipyard };
        port.services = SpacePortDefinition.PortServices.Sell;
        List<UpgradeOffer> offers = UpgradeShop.Offers(new[] { laser1, laser2 }, port, UpgradeShop.LookupFor(ship));
        Assert.IsFalse(offers.Exists(o => o.upgrade == laser2));
    }

    [Test]
    public void PortTradeInMultiplier_RaisesTheRefund_ButNeverPastTheBasis()
    {
        Ship ship = MakeShip(100);
        port.tradeInMultiplier = 1.25f;
        Assert.AreEqual(30, UpgradeShop.Quote(laser2, port, UpgradeShop.LookupFor(ship)).tradeIn); // 40 × 0.75

        var log = new List<ServiceLogRow>();
        UpgradeShop.Purchase(ship, laser2, port, log, 0);
        Assert.AreEqual(100 - 70, ship.Credits);
        Assert.AreEqual(30, log[0].credits);

        port.tradeInMultiplier = 5f;
        Assert.AreEqual(100, UpgradeShop.Quote(laser3, port, UpgradeShop.LookupFor(ship)).tradeIn); // capped at 100% of basis
    }

    [Test]
    public void UpgradeDiscountPerk_LowersThePrice_AndTheTradeInBasis()
    {
        Ship ship = MakeShip(100);
        Assert.AreEqual(90, UpgradeShop.Quote(laser2, port, UpgradeShop.LookupFor(ship), 0.9f).Cost);

        Assert.AreEqual(UpgradePurchaseResult.Installed, UpgradeShop.Purchase(ship, laser2, port, null, 0, 0.9f));
        Assert.AreEqual(100 - (90 - 24), ship.Credits);
        Assert.AreEqual(90, ship.GetInstalledRecord(UpgradeSlot.MiningLaser).tradeInBasis, "trade-in follows what was paid");
    }

    [Test]
    public void Offers_NothingWithoutUpgradeService()
    {
        Ship ship = MakeShip(0);
        port.services = SpacePortDefinition.PortServices.Sell;
        List<UpgradeOffer> offers = UpgradeShop.Offers(new[] { laser1, laser2 }, port, UpgradeShop.LookupFor(ship));
        Assert.IsTrue(offers.TrueForAll(o => o.state == UpgradeOfferState.Installed));
    }

    [Test]
    public void Purchase_PaysNetOfTradeIn_InstallsAndLogs()
    {
        Ship ship = MakeShip(100);
        var log = new List<ServiceLogRow>();

        Assert.AreEqual(UpgradePurchaseResult.Installed, UpgradeShop.Purchase(ship, laser2, port, log, 5));
        Assert.AreEqual(laser2, ship.GetInstalled(UpgradeSlot.MiningLaser));
        Assert.AreEqual(100 - 76, ship.Credits);
        Assert.AreEqual(2, log.Count);
        Assert.AreEqual(ServiceEvent.TradeIn, log[0].eventType);
        Assert.AreEqual(24, log[0].credits);
        Assert.AreEqual(ServiceEvent.Purchase, log[1].eventType);
        Assert.AreEqual(100, ship.GetInstalledRecord(UpgradeSlot.MiningLaser).tradeInBasis);
    }

    [Test]
    public void Purchase_RefusesWhenTooPoor_OrPrerequisiteMissing()
    {
        Ship ship = MakeShip(10);
        Assert.AreEqual(UpgradePurchaseResult.NotEnoughCredits, UpgradeShop.Purchase(ship, laser2, port, null, 0));
        Assert.AreEqual(10, ship.Credits);
        Assert.AreEqual(laser1, ship.GetInstalled(UpgradeSlot.MiningLaser));
        Assert.AreEqual(UpgradePurchaseResult.NeedsPrerequisite, UpgradeShop.Purchase(ship, laser3, port, null, 0));
        Assert.AreEqual(UpgradePurchaseResult.AlreadyInstalled, UpgradeShop.Purchase(ship, laser1, port, null, 0));
    }

    [Test]
    public void CargoUpgrade_AddsToHullBaseHold()
    {
        Ship ship = MakeShip(100);
        Assert.AreEqual(3, ship.CargoUnitsMax);
        UpgradeShop.Purchase(ship, cargo2, port, null, 0);
        Assert.AreEqual(5, ship.CargoUnitsMax);
        Assert.AreEqual(50, ship.Credits);
    }
}
