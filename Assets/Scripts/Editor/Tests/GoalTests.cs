using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Edit Mode tests for community goals: scheduler, clock, milestones and hand-in rules (15a); bonuses, NPC share and trip maths (15b).</summary>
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

    // ---------------------------------------------------------------- Rewards (step 15b)

    [Test]
    public void MetGoalGivesEachHelpingCrewABonusTheyClaimOnce()
    {
        goals.Update();
        GoalState goal = goals.Showing()[0];
        goal.targetPoints = 10;

        goals.Contribute(goal, "npc_001", 1, 0, "Hauler Hank");
        goals.Contribute(goal, "ship_b", 2, 0);
        goals.Contribute(goal, "ship_a", 7, 0);

        Assert.AreEqual(GoalStatus.Met, goal.status);
        Assert.AreEqual(2, goal.rewards.Count, "NPC traders get no bonus");
        StringAssert.Contains("bonus", news.Last(n => n.kind == GoalNewsKind.Met).text);

        var claimed = goals.ClaimBonuses("ship_a");
        Assert.AreEqual(1, claimed.Count);
        Assert.AreEqual(200 + 20 * 7, claimed[0].reward.bonusCredits);
        Assert.AreEqual(0, goals.ClaimBonuses("ship_a").Count, "a bonus is paid once");
        Assert.AreEqual(200 + 20 * 2, goals.ClaimBonuses("ship_b")[0].reward.bonusCredits);
    }

    [Test]
    public void BonusStartsAtTheBaseAndStopsAtTheCap()
    {
        GoalTemplateDefinition t = templates[0];
        Assert.AreEqual(220, GoalService.Bonus(t, 1));
        Assert.AreEqual(1500, GoalService.Bonus(t, 500));
    }

    [Test]
    public void MetGoalGivesItsSystemAPerk_ForTwoHours()
    {
        goals.Update();
        GoalState goal = goals.Showing()[0];
        GoalTemplateDefinition t = goals.Template(goal);
        t.perk = GoalPerk.RepairDiscount;
        t.perkAmount = 0.1f;
        string otherSystem = goal.systemId == sol.Id ? blue.Id : sol.Id;

        Assert.AreEqual(1f, goals.PerkFactor(goal.systemId, GoalPerk.RepairDiscount), "no perk while it's still running");
        goals.Contribute(goal, "ship_a", goal.targetPoints, 0);

        Assert.AreEqual(0.9f, goals.PerkFactor(goal.systemId, GoalPerk.RepairDiscount), 1e-5);
        Assert.AreEqual(1f, goals.PerkFactor(goal.systemId, GoalPerk.FuelDiscount), "only its own kind of perk");
        Assert.AreEqual(1f, goals.PerkFactor(otherSystem, GoalPerk.RepairDiscount), "only in its own system");
        StringAssert.Contains("10% off repairs for the next 2 hours", news.Last(n => n.kind == GoalNewsKind.Met).text);

        device += 2 * Hour - 60;
        goals.Update();
        Assert.AreEqual(0.9f, goals.PerkFactor(goal.systemId, GoalPerk.RepairDiscount), 1e-5);
        device += 120;
        goals.Update();
        Assert.AreEqual(1f, goals.PerkFactor(goal.systemId, GoalPerk.RepairDiscount), "the perk ends after two hours");
    }

    [Test]
    public void MetGoal_GivesEveryHelpingCrewItsBadgeAndTrail_Once()
    {
        goals.Update();
        GoalState goal = goals.Showing()[0];
        GoalTemplateDefinition t = goals.Template(goal);
        t.cosmetic = Make<CosmeticDefinition>("cos_test_trail");
        t.cosmetic.displayName = "Test Glow";
        goals.Contribute(goal, "ship_a", 1, 0);
        goals.Contribute(goal, "ship_b", goal.targetPoints, 0);

        StringAssert.Contains("the Test Glow engine trail", news.Last(n => n.kind == GoalNewsKind.Met).text);
        var crewA = new ShipState { id = "ship_a" };
        foreach ((GoalState g, GoalReward r) in goals.RewardsFor("ship_a"))
            Assert.AreEqual((true, true), CrewRewards.Grant(crewA, g, r.cosmeticId, 5));
        Assert.AreEqual(1, crewA.badges.Count, "a crew with 1 point still earns the badge");
        Assert.AreEqual(goal.templateId, crewA.badges[0].templateId);
        CollectionAssert.AreEqual(new[] { "cos_test_trail" }, crewA.cosmeticIds);

        goals.ClaimBonuses("ship_a");
        foreach ((GoalState g, GoalReward r) in goals.RewardsFor("ship_a"))
            Assert.AreEqual((false, false), CrewRewards.Grant(crewA, g, r.cosmeticId, 9), "claimed rewards stay listed but don't grant twice");
        Assert.AreEqual(1, crewA.badges.Count);
        Assert.IsEmpty(goals.RewardsFor("ship_c"), "crews that didn't help get nothing");
    }

    [Test]
    public void CrewsFitOnlyTrailsTheyOwn()
    {
        var crew = new ShipState();
        Assert.IsTrue(CrewRewards.Owns(crew, ""), "the standard flame is always yours");
        Assert.IsFalse(CrewRewards.Owns(crew, "cos_test_trail"));
        crew.cosmeticIds.Add("cos_test_trail");
        Assert.IsTrue(CrewRewards.Owns(crew, "cos_test_trail"));
    }

    [Test]
    public void TrailFade_KeepsTheEffectsTimingAndTransparency()
    {
        var original = new Gradient();
        original.SetKeys(
            new[] { new GradientColorKey(Color.white, 0.5f), new GradientColorKey(Color.red, 0.75f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });

        Gradient faded = EngineTrail.FadeTo(original, Color.blue);

        Color early = faded.Evaluate(0.4f), late = faded.Evaluate(0.8f);
        Assert.AreEqual(1f, Mathf.Min(early.r, early.g, early.b), 1e-3, "white until the original fade starts");
        Assert.AreEqual(0f, late.r, 1e-3);
        Assert.AreEqual(1f, late.b, 1e-3, "the trail's fade colour after the last key");
        Assert.AreEqual(0f, faded.Evaluate(1f).a, 1e-3, "keeps the original fade-out");
    }

    [Test]
    public void SellBonusPerk_OnlyRaisesTheGoalsOwnItems()
    {
        goals.Update();
        GoalState goal = goals.Showing()[0];
        GoalTemplateDefinition t = goals.Template(goal);
        t.perk = GoalPerk.SellBonus;
        t.perkAmount = 0.1f;
        goals.Contribute(goal, "ship_a", goal.targetPoints, 0);

        CollectibleItem wanted = t.Accepts(ore) ? (CollectibleItem)ore : bandages;
        CollectibleItem other = wanted == ore ? (CollectibleItem)bandages : ore;
        Assert.AreEqual(1.1f, goals.PerkFactor(goal.systemId, GoalPerk.SellBonus, wanted), 1e-5);
        Assert.AreEqual(1f, goals.PerkFactor(goal.systemId, GoalPerk.SellBonus, other));
    }

    [Test]
    public void RareFinds_TakesOnlyRarerVariants_AndScoresByRarity()
    {
        GoalTemplateDefinition t = Template("goal_test_science", "science", GoalTwist.RareFinds, bluePort, ItemCategories.Refinable);
        var g = new GoalState { systemId = blue.Id };
        var plain = new ItemInstance { itemId = ore.Id, condition = 1f };

        Assert.AreEqual(GoalRefusal.NotRare, GoalService.Check(t, g, plain, ore, false, 1f));
        Assert.AreEqual(GoalRefusal.None, GoalService.Check(t, g, plain, ore, false, 1.5f));
        Assert.AreEqual(3, GoalService.Points(t, plain, ore, 1.3f), "Pristine");
        Assert.AreEqual(4, GoalService.Points(t, plain, ore, 1.4f), "Pure");
        Assert.AreEqual(5, GoalService.Points(t, plain, ore, 1.5f), "Glittering");
    }

    [Test]
    public void ExpiredGoalPaysNoBonus()
    {
        goals.Update();
        GoalState goal = goals.Showing()[0];
        goals.Contribute(goal, "ship_a", 1, 0);
        device = goal.deadlineUtc + 1;

        goals.Update();

        Assert.AreEqual(GoalStatus.Expired, goal.status);
        Assert.AreEqual(0, goals.ClaimBonuses("ship_a").Count);
    }

    [Test]
    public void NpcHandInsStopAtTheirShareOfTheTarget()
    {
        goals.Update();
        GoalState goal = goals.Showing()[0];
        goal.targetPoints = 20; // 20% = 4 points for NPCs

        Assert.IsTrue(goals.Contribute(goal, "npc_001", 3, 0, "Hauler Hank"));
        Assert.IsFalse(goals.Contribute(goal, "npc_002", 2, 0, "Trader Tess"), "3 + 2 is past the NPCs' 4 points");
        Assert.IsTrue(goals.Contribute(goal, "npc_002", 1, 0, "Trader Tess"));
        Assert.AreEqual(0, goals.NpcRoom(goal));
        Assert.IsTrue(goals.Contribute(goal, "ship_a", 5, 0), "crews are never capped");
    }

    [Test]
    public void UnclaimedBonusOutlastsTheFinishedGoalCleanup()
    {
        goals.Update();
        GoalState met = goals.Showing()[0];
        goals.Contribute(met, "ship_a", met.targetPoints, 0);
        for (int i = 0; i < 8; i++) // each round ends both running goals: 16 more finished goals
        {
            device = goals.Showing().Max(g => g.status == GoalStatus.Active ? g.deadlineUtc : g.endedAtUtc + settings.goalShowcaseMinutes * 60.0) + 1;
            goals.Update();
        }

        Assert.IsTrue(universe.goals.goals.Contains(met));
        Assert.AreEqual(1, goals.ClaimBonuses("ship_a").Count);
    }

    [Test]
    public void RouteFuelOnlyTakesLinksTheHyperdriveReaches()
    {
        (SolarSystemDefinition far, List<JumpRingDefinition> rings) = Galaxy3();

        Assert.AreEqual(45, GoalTrips.RouteFuel(rings, sol, far, 30f, 2f), "direct: 22.4 x 2");
        Assert.AreEqual(49, GoalTrips.RouteFuel(rings, sol, far, 16f, 2f), "through Blue: 20 + 29");
        Assert.AreEqual(-1, GoalTrips.RouteFuel(rings, sol, far, 5f, 2f));
        Assert.AreEqual(0, GoalTrips.RouteFuel(rings, sol, sol, 5f, 2f));
        Assert.AreEqual(52, GoalTrips.PerTrip(3, 50, 49, 1f), "3 x 50 minus 98 fuel there and back");
    }

    [Test]
    public void WorthTheTripWeighsPayAndBonusAgainstFuelAndSupplies()
    {
        (SolarSystemDefinition far, List<JumpRingDefinition> rings) = Galaxy3();
        SpacePortDefinition farPort = Port("port_test_far", far);
        GoalTemplateDefinition t = Template("goal_test_far", "far", GoalTwist.None, farPort, ItemCategories.Refinable);
        var items = new List<CollectibleItem> { ore, bandages };

        GoalTripCheck free = GoalTrips.WorthTheTrip(t, items, 3, rings, 16f, 2f, 1f, item => true);
        Assert.AreSame(sol, free.from, "the farthest system within reach");
        Assert.AreEqual(98, free.fuelCost);
        Assert.AreEqual(150, free.pay, "3 ore x 40 x 1.25");
        Assert.AreEqual(260, free.bonus);
        Assert.IsTrue(free.worthIt);

        t.baseBonus = 0;
        t.perPointBonus = 0;
        GoalTripCheck bought = GoalTrips.WorthTheTrip(t, items, 3, rings, 16f, 2f, 1f, item => false);
        Assert.AreEqual(120, bought.supplyCost);
        Assert.IsFalse(bought.worthIt, "150 pay is under 1.5 x (98 + 120)");

        t.twist = GoalTwist.CollectedHere;
        Assert.AreEqual(0, GoalTrips.WorthTheTrip(t, items, 3, rings, 16f, 2f, 1f, item => true).fuelCost, "collected in its own system");
    }

    /// <summary>Sol (0,0), Blue (10,0), Far (20,10); every system's ring links to the other two.</summary>
    private (SolarSystemDefinition far, List<JumpRingDefinition> rings) Galaxy3()
    {
        var far = Make<SolarSystemDefinition>("sys_test_far");
        sol.mapPosition = new Vector2(0, 0);
        blue.mapPosition = new Vector2(10, 0);
        far.mapPosition = new Vector2(20, 10);
        var rings = new List<JumpRingDefinition>();
        foreach (SolarSystemDefinition system in new[] { sol, blue, far })
        {
            var ring = Make<JumpRingDefinition>($"ring_test_{system.Id}");
            ring.system = system;
            foreach (SolarSystemDefinition other in new[] { sol, blue, far })
                if (other != system)
                    ring.links.Add(other);
            rings.Add(ring);
        }
        return (far, rings);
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
