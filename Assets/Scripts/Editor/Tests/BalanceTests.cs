using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Edit Mode tests for the upgrade balance step: spawn caps and the time to buy every upgrade.</summary>
public class BalanceTests
{
    private readonly List<Object> created = new List<Object>();
    private SolarSystemDefinition system;
    private SpacePortDefinition port;

    [SetUp]
    public void SetUp()
    {
        system = Make<SolarSystemDefinition>("sys_test");
        port = Make<SpacePortDefinition>("port_test");
        port.system = system;
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            Object.DestroyImmediate(o);
        created.Clear();
    }

    [Test]
    public void RealContent_FocusedCrewNeedsAtLeastTwoHoursForEveryUpgrade()
    {
        List<BalanceStep> steps = UpgradeBalance.Fastest(UpgradeBalance.RealContent(), new BalanceAssumptions(), out string home);
        Assert.IsNotEmpty(steps, "there are upgrades to buy");
        float hours = UpgradeBalance.Hours(steps);
        Assert.GreaterOrEqual(hours, UpgradeBalance.FloorHours,
            $"a focused crew working {home} buys everything in {hours:0.0} h; see Tools > Content > Upgrade Balance Report");
    }

    [Test]
    public void RealContent_EveryUpgradeForSaleCanBeBought()
    {
        BalanceContent content = UpgradeBalance.RealContent();
        List<BalanceStep> steps = UpgradeBalance.Fastest(content, new BalanceAssumptions(), out _);
        Assert.IsFalse(float.IsInfinity(UpgradeBalance.Hours(steps)), $"stuck before {steps.LastOrDefault().upgrade?.Id}");
        int wanted = content.upgrades.Count(u => u != null && u.forSale && !content.hull.startingParts.Contains(u));
        Assert.AreEqual(wanted, steps.Count, "every part for sale is reached through its prerequisites");
    }

    [Test]
    public void RealContent_EveryFloatingPassengerHasALivePortToGoTo()
    {
        BalanceContent content = UpgradeBalance.RealContent();
        foreach (ItemSpawnDefinition s in content.spawns.Where(s => s != null && s.item is LivingCargo && s.system != null))
        {
            DeliveryDefinition fare = content.deliveries.Find(d => d != null && d.source == DeliveryDefinition.Source.Found && d.item == s.item && d.originSystem == s.system)
                                      ?? content.deliveries.Find(d => d != null && d.source == DeliveryDefinition.Source.Found && d.item == s.item && d.originSystem == null);
            Assert.IsNotNull(fare, $"{s.item.Id} floats in {s.system.Id} but deliveries.csv has no Found row for it there");
            Assert.IsNotNull(fare.destinationPort, $"{fare.Id} has no destination port");
            Assert.IsFalse(fare.destinationPort.Retired, $"{fare.Id} goes to retired {fare.destinationPort.Id}");
        }
    }

    [Test]
    public void Plan_BuysCheapestFirstAndTradesInTheOldPart()
    {
        UpgradeDefinition t1 = Part("upg_test_t1", 1, 50, null);
        UpgradeDefinition t2 = Part("upg_test_t2", 2, 100, t1);
        UpgradeDefinition t3 = Part("upg_test_t3", 3, 1000, t2);
        BalanceContent c = Content(new[] { t3, t2, t1 }, t1, Item<RefinableItem>("itm_test_ore", 50));

        List<BalanceStep> steps = UpgradeBalance.Plan(c, system.Id, new BalanceAssumptions());

        CollectionAssert.AreEqual(new[] { t2, t3 }, steps.Select(s => s.upgrade).ToArray(), "tier 3 waits for tier 2");
        Assert.AreEqual(100 - 30, steps[0].netCost, "the starter part trades in at 60%");
        Assert.AreEqual(1000 - 60, steps[1].netCost);
        Assert.Greater(steps[1].totalHours, steps[0].totalHours);
    }

    [Test]
    public void Plan_FloodingAPortSlowsTheCrewUnlessThePortUsesItUp()
    {
        UpgradeDefinition t1 = Part("upg_test_t1", 1, 0, null);
        UpgradeDefinition t2 = Part("upg_test_t2", 2, 20000, t1);
        RefinableItem ore = Item<RefinableItem>("itm_test_ore", 50);
        BalanceContent flooded = Content(new[] { t1, t2 }, t1, ore);
        BalanceContent hungry = Content(new[] { t1, t2 }, t1, ore);
        PortDemandDefinition demand = Make<PortDemandDefinition>("dem_test");
        demand.port = port;
        demand.item = ore;
        demand.targetStock = 20;
        demand.consumptionPerHour = 1000;
        hungry.demand.Add(demand);

        float floodedHours = UpgradeBalance.Hours(UpgradeBalance.Plan(flooded, system.Id, new BalanceAssumptions()));
        float hungryHours = UpgradeBalance.Hours(UpgradeBalance.Plan(hungry, system.Id, new BalanceAssumptions()));

        Assert.Greater(floodedHours, hungryHours * 1.5f, "selling the same item over and over drops its price");
    }

    [Test]
    public void Plan_PassengersPayOnlyWithAContractFromThisSystem()
    {
        UpgradeDefinition t1 = Part("upg_test_t1", 1, 0, null);
        UpgradeDefinition t2 = Part("upg_test_t2", 2, 2000, t1);
        LivingCargo person = Item<LivingCargo>("itm_test_person", 300);
        var a = new BalanceAssumptions { maxHours = 5f };
        BalanceContent noContract = Content(new[] { t1, t2 }, t1, person);
        Assert.IsTrue(float.IsInfinity(UpgradeBalance.Hours(UpgradeBalance.Plan(noContract, system.Id, a))), "no one to deliver them to");

        BalanceContent contract = Content(new[] { t1, t2 }, t1, person);
        DeliveryDefinition fare = Make<DeliveryDefinition>("dlv_test_found");
        fare.item = person;
        fare.originSystem = system;
        fare.source = DeliveryDefinition.Source.Found;
        fare.baseReward = 300;
        contract.deliveries.Add(fare);
        Assert.Less(UpgradeBalance.Hours(UpgradeBalance.Plan(contract, system.Id, a)), 5f);
    }

    [Test]
    public void SpawnBudget_FillsFirstVisitThenRefillsOnATimer()
    {
        var budget = new SpawnBudget(3, 15f);
        for (int i = 0; i < 3; i++)
        {
            Assert.IsTrue(budget.MaySpawn("sys_a", i, 0), "first visit fills straight up");
            budget.Spawned("sys_a", 0);
        }
        Assert.IsFalse(budget.MaySpawn("sys_a", 3, 0), "never above the cap");

        Assert.IsTrue(budget.MaySpawn("sys_a", 2, 1), "a pickup leaves a gap that refills");
        budget.Spawned("sys_a", 1);
        Assert.IsFalse(budget.MaySpawn("sys_a", 2, 10), "the next one waits for the refill timer");
        Assert.IsTrue(budget.MaySpawn("sys_a", 2, 16));

        Assert.IsTrue(budget.MaySpawn("sys_b", 0, 10), "each system has its own budget");
        Assert.IsFalse(budget.MaySpawn("", 0, 10), "nowhere is not a system");
    }

    private BalanceContent Content(UpgradeDefinition[] upgrades, UpgradeDefinition starter, CollectibleItem debris)
    {
        ShipHullDefinition hull = Make<ShipHullDefinition>("hull_test");
        hull.startingParts = new[] { starter };
        ItemSpawnDefinition spawn = Make<ItemSpawnDefinition>("spn_test");
        spawn.system = system;
        spawn.item = debris;
        spawn.source = ItemSpawnDefinition.Source.DebrisField;
        spawn.weight = 10;
        EconomySettings settings = EconomySettings.CreateDefaults();
        created.Add(settings);
        return new BalanceContent
        {
            upgrades = upgrades.ToList(),
            hull = hull,
            spawns = new List<ItemSpawnDefinition> { spawn },
            ports = new List<SpacePortDefinition> { port },
            settings = settings,
        };
    }

    private T Item<T>(string id, int value) where T : CollectibleItem
    {
        T item = Make<T>(id);
        item.baseValue = value;
        return item;
    }

    private UpgradeDefinition Part(string id, int tier, int cost, UpgradeDefinition prerequisite)
    {
        UpgradeDefinition u = Make<UpgradeDefinition>(id);
        u.slot = UpgradeSlot.Thrusters;
        u.tier = tier;
        u.cost = cost;
        u.prerequisite = prerequisite;
        u.tradeInRate = 0.6f;
        u.stats = new List<UpgradeStat> { new UpgradeStat(StatKeys.ThrustSpeed, 10f + tier) };
        return u;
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
}
