using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for the galaxy map's routes, links and stick picking.</summary>
public class GalaxyRouteTests
{
    private readonly List<Object> created = new List<Object>();
    private SolarSystemDefinition sol, blue, green, far;
    private List<JumpRingDefinition> rings;

    /// <summary>Sol (0,0), Blue (10,0), Green (20,0), Far (10,30). Sol-Blue-Green in a line, Sol-Green direct, Far only from Blue.</summary>
    [SetUp]
    public void SetUp()
    {
        sol = MakeSystem("sys_test_sol", 0, 0);
        blue = MakeSystem("sys_test_blue", 10, 0);
        green = MakeSystem("sys_test_green", 20, 0);
        far = MakeSystem("sys_test_far", 10, 30);
        rings = new List<JumpRingDefinition>
        {
            Ring(sol, blue, green),
            Ring(blue, sol, green, far),
            Ring(green, blue, sol),
            Ring(far, blue),
        };
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null)
                Object.DestroyImmediate(o);
        created.Clear();
    }

    [Test]
    public void RouteTakesTheLeastFuelWithinTheHyperdrivesRange()
    {
        GalaxyRoute shortRange = GalaxyRoutes.Find(rings, sol, green, 16f, 2f);
        CollectionAssert.AreEqual(new[] { sol, blue, green }, shortRange.stops, "the 20-unit direct link is too far");
        Assert.AreEqual(40, shortRange.fuel);
        Assert.AreEqual(2, shortRange.Jumps);
        Assert.AreSame(blue, shortRange.NextStop);

        GalaxyRoute longRange = GalaxyRoutes.Find(rings, sol, green, 25f, 2f);
        Assert.AreEqual(40, longRange.fuel, "direct costs the same 40 fuel");
        Assert.LessOrEqual(longRange.Jumps, 2);
    }

    [Test]
    public void RouteIsEmptyWhenTheHyperdriveCantReach()
    {
        Assert.IsFalse(GalaxyRoutes.Find(rings, sol, far, 16f, 2f).Found, "Blue to Far is 30");
        GalaxyRoute there = GalaxyRoutes.Find(rings, sol, far, 30f, 2f);
        CollectionAssert.AreEqual(new[] { sol, blue, far }, there.stops);
        Assert.IsTrue(there.Uses(far, blue));
        Assert.IsFalse(there.Uses(sol, green));

        GalaxyRoute stay = GalaxyRoutes.Find(rings, sol, sol, 16f, 2f);
        Assert.AreEqual(0, stay.Jumps);
        Assert.IsNull(stay.NextStop);
    }

    [Test]
    public void LinksAreListedOncePerPairAndKnowTheirRange()
    {
        List<GalaxyLink> links = GalaxyRoutes.Links(rings, 16f, 2f);
        Assert.AreEqual(4, links.Count, "Sol-Blue, Sol-Green, Blue-Green, Blue-Far");
        GalaxyLink direct = links.Single(l => (l.a == sol && l.b == green) || (l.a == green && l.b == sol));
        Assert.IsFalse(direct.inRange);
        Assert.AreEqual(40, direct.fuel);
        Assert.IsTrue(links.Single(l => (l.a == sol && l.b == blue) || (l.a == blue && l.b == sol)).inRange);
    }

    [Test]
    public void StickPushPicksTheNearestSystemThatWay()
    {
        var all = new[] { sol, blue, green, far };
        Assert.AreSame(blue, GalaxyRoutes.Step(all, sol, Vector2.right), "nearer than Green");
        Assert.AreSame(far, GalaxyRoutes.Step(all, blue, Vector2.up));
        Assert.AreSame(blue, GalaxyRoutes.Step(all, green, Vector2.left));
        Assert.IsNull(GalaxyRoutes.Step(all, sol, Vector2.left), "nothing that way");
    }

    private SolarSystemDefinition MakeSystem(string id, float x, float y)
    {
        var s = Make<SolarSystemDefinition>(id);
        s.mapPosition = new Vector2(x, y);
        return s;
    }

    private JumpRingDefinition Ring(SolarSystemDefinition system, params SolarSystemDefinition[] links)
    {
        var ring = Make<JumpRingDefinition>($"ring_{system.Id}");
        ring.system = system;
        ring.links.AddRange(links);
        return ring;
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
