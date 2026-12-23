using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Edit Mode tests for community goals (step 15a): scheduler, clock, milestones and hand-in rules.</summary>
public class GoalTests
{
    private const double Hour = 3600.0;

    private readonly List<Object> created = new List<Object>();
    private UniverseState universe;
    private EconomySettings settings;
    private double device;
    private List<GoalTemplateDefinition> templates;
    private GoalService goals;
    private readonly List<GoalNews> news = new List<GoalNews>();
    private SolarSystemDefinition sol, blue, green;
    private SpacePortDefinition solCity, solMarket, bluePort, greenPort;
    private RefinableItem ore;
    private MedicalSupply bandages;
    private ShipPart gear;

    [SetUp]
    public void SetUp()
    {
        sol = Make<SolarSystemDefinition>("sys_test_sol");
        blue = Make<SolarSystemDefinition>("sys_test_blue");
        green = Make<SolarSystemDefinition>("sys_test_green");
        solCity = Port("port_test_city", sol);
        solMarket = Port("port_test_market", sol);
        bluePort = Port("port_test_blue", blue);
        greenPort = Port("port_test_green", green);

        ore = Make<RefinableItem>("itm_test_ore");
        ore.purityPercentage = 100f;
        ore.baseValue = 40;
        bandages = Make<MedicalSupply>("itm_test_bandages");
        bandages.baseValue = 80;
        gear = Make<ShipPart>("itm_test_gear");
        gear.baseValue = 20;

        templates = new List<GoalTemplateDefinition>
        {
            Template("goal_test_sniffles", "sniffles", GoalTwist.GoodCondition, solCity, ItemCategories.Medical),
            Template("goal_test_debris", "debris", GoalTwist.CollectedHere, bluePort, ItemCategories.Refinable),
            Template("goal_test_build", "construction", GoalTwist.Purity, greenPort, ItemCategories.Refinable),
        };

        settings = EconomySettings.CreateDefaults();
        created.Add(settings);
        universe = new UniverseState();
        device = 1_000_000;
        news.Clear();
        goals = new GoalService(() => universe, () => templates, () => device, () => settings, seed: 7);
        goals.News += n => news.Add(n);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null)
                Object.DestroyImmediate(o);
        created.Clear();
    }

    // ---------------------------------------------------------------- Scheduler

    [Test]
    public void StartsTwoGoalsInDifferentSystemsWithStaggeredDeadlines()
    {
        goals.Update();

        List<GoalState> showing = goals.Showing();
        Assert.AreEqual(2, showing.Count);
        Assert.AreNotEqual(showing[0].systemId, showing[1].systemId);
        Assert.AreNotEqual(showing[0].theme, showing[1].theme);
        foreach (GoalState g in showing)
        {
            Assert.GreaterOrEqual(g.deadlineUtc, device + 2 * Hour - 0.01);
            Assert.LessOrEqual(g.deadlineUtc, device + 4 * Hour + 0.01);
        }
        Assert.GreaterOrEqual(Math.Abs(showing[0].deadlineUtc - showing[1].deadlineUtc), settings.goalStaggerMinutes * 60.0);
        Assert.AreEqual(2, news.Count(n => n.kind == GoalNewsKind.Started));
    }

    [Test]
    public void ExpiredGoalIsReplacedAndTheThemeDoesNotRepeat()
    {
        goals.Update();
        GoalState first = goals.Showing().OrderBy(g => g.deadlineUtc).First();
        device = first.deadlineUtc + 1;

        goals.Update();

        Assert.AreEqual(GoalStatus.Expired, first.status);
        Assert.IsTrue(news.Any(n => n.kind == GoalNewsKind.Expired && n.goal == first));
        List<GoalState> showing = goals.Showing();
        Assert.AreEqual(2, showing.Count, "a replacement starts at once");
        Assert.IsFalse(showing.Any(g => g.theme == first.theme && g.status == GoalStatus.Active && g != first),
            "the theme that just ended doesn't start again while another is free");
    }

    [Test]
    public void ClockSetBackwardsFreezesGoalTimers()
    {
        goals.Update();
        double before = goals.Now;
        device -= 5 * Hour;

        goals.Update();

        Assert.AreEqual(before, goals.Now);
        Assert.IsTrue(goals.Showing().All(g => g.status == GoalStatus.Active));
    }

    [Test]
    public void PickDeadlineKeepsTheGapFromOtherDeadlines()
    {
        var others = new List<double> { 2.5 * Hour, 3.5 * Hour };
        for (int seed = 1; seed <= 20; seed++)
        {
            double d = GoalService.PickDeadline(0, 2f, 4f, others, 1800, new System.Random(seed));
            Assert.That(d, Is.InRange(2 * Hour, 4 * Hour));
            Assert.IsTrue(others.All(o => Math.Abs(d - o) >= 1800), $"seed {seed}: {d / Hour:0.00}h");
        }
    }

    // ---------------------------------------------------------------- Progress

    [Test]
    public void HandInsReachMilestonesThenMeetTheGoal()
    {
        goals.Update();
        GoalState goal = goals.Showing()[0];
        goal.targetPoints = 4;

        for (int i = 0; i < 4; i++)
            Assert.IsTrue(goals.Contribute(goal, "ship_a", 1, 50));

        CollectionAssert.AreEqual(new[] { 25, 50, 75 }, news.Where(n => n.kind == GoalNewsKind.Milestone).Select(n => n.percent).ToArray());
        Assert.AreEqual(GoalStatus.Met, goal.status);
        Assert.IsTrue(news.Any(n => n.kind == GoalNewsKind.Met));
        Assert.AreEqual(4, goal.contributions[0].points);
        Assert.AreEqual(200, goal.contributions[0].creditsPaid);
        Assert.IsFalse(goals.Contribute(goal, "ship_a", 1, 50), "a met goal takes no more");
    }

    [Test]
    public void MetGoalHoldsItsSlotWhileShowingItsStory()
    {
        goals.Update();
        GoalState goal = goals.Showing()[0];
        goals.Contribute(goal, "ship_a", goal.targetPoints, 0);

        goals.Update();
        Assert.IsTrue(goals.Showing().Contains(goal));
        Assert.AreEqual(2, goals.Showing().Count);

        device += settings.goalShowcaseMinutes * 60.0 + 1;
        goals.Update();
        Assert.IsFalse(goals.Showing().Contains(goal));
        Assert.AreEqual(2, goals.Showing().Count);
    }

    // ---------------------------------------------------------------- Hand-in rules

    [Test]
    public void ItemsBoughtAtTheDropoffPortDoNotCount()
    {
        GoalTemplateDefinition t = templates[0];
        var goal = new GoalState { systemId = sol.Id };
        ItemInstance boughtHere = ItemInstance.Create(bandages, AcquisitionSource.Bought, sol.Id, 0);
        boughtHere.purchasedPortId = solCity.Id;
        ItemInstance boughtElsewhere = ItemInstance.Create(bandages, AcquisitionSource.Bought, sol.Id, 0);
        boughtElsewhere.purchasedPortId = solMarket.Id;

        Assert.AreEqual(GoalRefusal.BoughtHere, GoalService.Check(t, goal, boughtHere, bandages, false));
        Assert.AreEqual(GoalRefusal.None, GoalService.Check(t, goal, boughtElsewhere, bandages, false));
        Assert.AreEqual(GoalRefusal.NotWanted, GoalService.Check(t, goal, ItemInstance.Create(ore, AcquisitionSource.Mined, sol.Id, 0), ore, false));
        Assert.AreEqual(GoalRefusal.OnDelivery, GoalService.Check(t, goal, boughtElsewhere, bandages, true));
    }

    [Test]
    public void CollectedHereNeedsItemsFromTheGoalsSystem()
    {
        GoalTemplateDefinition t = templates[1];
        var goal = new GoalState { systemId = blue.Id };

        Assert.AreEqual(GoalRefusal.None, GoalService.Check(t, goal, ItemInstance.Create(ore, AcquisitionSource.Debris, blue.Id, 0), ore, false));
        Assert.AreEqual(GoalRefusal.NotFromHere, GoalService.Check(t, goal, ItemInstance.Create(ore, AcquisitionSource.Debris, sol.Id, 0), ore, false));
        ItemInstance bought = ItemInstance.Create(ore, AcquisitionSource.Bought, blue.Id, 0);
        bought.purchasedPortId = solMarket.Id;
        Assert.AreEqual(GoalRefusal.NotFromHere, GoalService.Check(t, goal, bought, ore, false));
    }

    [Test]
    public void PointsFollowTheTwist()
    {
        GoalTemplateDefinition sniffles = templates[0];
        Assert.AreEqual(2, GoalService.Points(sniffles, ItemInstance.Create(bandages, AcquisitionSource.Debris, "", 0, null, 0.9f), bandages, 1f));
        Assert.AreEqual(1, GoalService.Points(sniffles, ItemInstance.Create(bandages, AcquisitionSource.Debris, "", 0, null, 0.5f), bandages, 1f));

        GoalTemplateDefinition build = templates[2];
        Assert.AreEqual(1, GoalService.Points(build, ItemInstance.Create(ore, AcquisitionSource.Mined, "", 0), ore, 1f));
        Assert.AreEqual(2, GoalService.Points(build, ItemInstance.Create(ore, AcquisitionSource.Mined, "", 0), ore, 1.4f), "a Pure variant");

        GoalTemplateDefinition beacon = Template("goal_test_beacon", "beacon", GoalTwist.Salvaged, bluePort, ItemCategories.ShipPart);
        Assert.AreEqual(2, GoalService.Points(beacon, ItemInstance.Create(gear, AcquisitionSource.Debris, "", 0), gear, 1f));
        Assert.AreEqual(1, GoalService.Points(beacon, ItemInstance.Create(gear, AcquisitionSource.Bought, "", 0), gear, 1f));

        GoalTemplateDefinition plain = Template("goal_test_plain", "plain", GoalTwist.None, bluePort, ItemCategories.Refinable);
        Assert.AreEqual(2, GoalService.Points(plain, ItemInstance.Create(ore, AcquisitionSource.Mined, "", 0), ore, 1.5f), "rarer variants count more");
    }

    [Test]
    public void HandInPaysTheBetterOfPortPriceAndBaseValueWithThePremium()
    {
        GoalTemplateDefinition t = templates[0];
        t.contributionPremium = 1.25f;
        Assert.AreEqual(125, GoalService.Price(t, bandages, 100));
        Assert.AreEqual(100, GoalService.Price(t, bandages, 30), "base value 80 x 1.25");
    }

    // ---------------------------------------------------------------- Space junk and goal details

    [Test]
    public void GoalJunkOnlySpawnsWhileItsGoalRuns()
    {
        SpaceJunk junk = Make<SpaceJunk>("itm_test_junk");
        GoalTemplateDefinition cleanup = Template("goal_test_cleanup", "cleanup", GoalTwist.CollectedHere, bluePort, ItemCategories.SpaceJunk);
        ItemSpawnDefinition spawn = Make<ItemSpawnDefinition>("spn_test_junk");
        spawn.system = blue;
        spawn.item = junk;
        spawn.source = ItemSpawnDefinition.Source.DebrisField;
        spawn.goal = cleanup;
        var db = ScriptableObject.CreateInstance<ContentDatabase>();
        created.Add(db);
        db.EditorSetEntries(new List<ContentDefinition> { blue, junk, cleanup, spawn });
        bool running = false;
        var catalog = new ItemCatalog(db, seed: 3) { GoalRunning = id => running && id == cleanup.Id };

        Assert.IsNull(catalog.PickSpawn(blue.Id, ItemSpawnDefinition.Source.DebrisField, 1));
        running = true;
        Assert.AreEqual(junk, catalog.PickSpawn(blue.Id, ItemSpawnDefinition.Source.DebrisField, 1));
    }

    [Test]
    public void CleanupBriefSaysWhereJunkFloatsAndNotWhereToBuyIt()
    {
        SpaceJunk junk = Make<SpaceJunk>("itm_test_junk");
        junk.itemName = "Dented Hatch";
        var category = Make<ItemCategoryDefinition>(ItemCategories.SpaceJunk);
        category.displayName = "Space Junk";
        blue.displayName = "Blue System";
        GoalTemplateDefinition cleanup = Template("goal_test_cleanup", "cleanup", GoalTwist.CollectedHere, bluePort, ItemCategories.SpaceJunk);
        ItemSpawnDefinition spawn = Make<ItemSpawnDefinition>("spn_test_junk");
        spawn.system = blue;
        spawn.item = junk;
        spawn.goal = cleanup;
        var goal = new GoalState { systemId = blue.Id, targetPoints = 10, points = 5 };

        GoalBrief brief = GoalBriefs.Build(cleanup, goal, 3600, new CollectibleItem[] { junk, ore }, new[] { category },
            new[] { spawn }, item => new[] { solMarket });

        StringAssert.Contains("Space Junk (Dented Hatch)", brief.needs);
        Assert.AreEqual(1, brief.find.Count);
        StringAssert.Contains("Pick up floating Dented Hatch", brief.find[0]);
        StringAssert.Contains("Blue System", brief.find[0]);
        StringAssert.Contains("only float there while this goal runs", brief.find[0]);
        StringAssert.Contains("Only things you pick up or mine in Blue System count", brief.rule);
        StringAssert.Contains("from Blue System to", brief.oneLine);
    }

    // ---------------------------------------------------------------- Helpers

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

    private SpacePortDefinition Port(string id, SolarSystemDefinition system)
    {
        var p = Make<SpacePortDefinition>(id);
        p.system = system;
        p.displayName = id;
        return p;
    }

    private GoalTemplateDefinition Template(string id, string theme, GoalTwist twist, SpacePortDefinition port, string category)
    {
        var t = Make<GoalTemplateDefinition>(id);
        t.theme = theme;
        t.title = id;
        t.twist = twist;
        t.minCondition = 0.8f;
        t.dropoffPorts.Add(port);
        t.acceptedCategoryIds.Add(category);
        t.targetPointsLocal = 20;
        t.durationHoursMin = 2f;
        t.durationHoursMax = 4f;
        return t;
    }
}
