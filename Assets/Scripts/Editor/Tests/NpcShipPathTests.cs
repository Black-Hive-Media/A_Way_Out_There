using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for where visible NPC ships are drawn (NpcShipPath).</summary>
public class NpcShipPathTests
{
    private readonly List<Object> created = new List<Object>();
    private SolarSystemDefinition here;
    private SolarSystemDefinition away;
    private SpacePortDefinition portA;
    private SpacePortDefinition portB;
    private SpacePortDefinition awayPort;

    [SetUp]
    public void SetUp()
    {
        here = Make<SolarSystemDefinition>("sys_here");
        away = Make<SolarSystemDefinition>("sys_away");
        portA = Port("port_a", here, new Vector2(0, -20));
        portB = Port("port_b", here, new Vector2(40, 0));
        awayPort = Port("port_away", away, new Vector2(10, 0));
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

    private SpacePortDefinition Port(string id, SolarSystemDefinition system, Vector2 position)
    {
        var port = Make<SpacePortDefinition>(id);
        port.system = system;
        port.position = position;
        return port;
    }

    private static NpcShipPath.Pose At(SpacePortDefinition from, SpacePortDefinition to, float progress, float tripDistance = 0f) =>
        NpcShipPath.Evaluate(from, to, progress, "sys_here", tripDistance, Vector2.zero, Vector2.zero, 0f);

    [Test]
    public void LocalTrip_IsHalfwayAtHalfProgress_AndFacesDestination()
    {
        NpcShipPath.Pose pose = At(portA, portB, 0.5f);
        Assert.IsTrue(pose.visible);
        Assert.That(Vector2.Distance(pose.position, new Vector2(20, -10)), Is.LessThan(1e-4f));
        Assert.That(Vector2.Distance(pose.heading, (portB.position - portA.position).normalized), Is.LessThan(1e-4f));
    }

    [Test]
    public void Arrived_IsParkedAtDestination()
    {
        NpcShipPath.Pose pose = At(portA, portB, 1f);
        Assert.IsTrue(pose.visible);
        Assert.IsTrue(pose.Parked);
        Assert.AreEqual(portB.position, pose.position);
    }

    [Test]
    public void ArrivingFromAnotherSystem_OnlySeenOnTheLastLeg()
    {
        // Trip 100 long; port_a is 20 from the centre, so it's seen for the last 20%.
        Assert.IsFalse(At(awayPort, portA, 0.7f, 100f).visible);
        NpcShipPath.Pose pose = At(awayPort, portA, 0.9f, 100f);
        Assert.IsTrue(pose.visible);
        Assert.That(Vector2.Distance(pose.position, new Vector2(0, -10)), Is.LessThan(1e-4f));
    }

    [Test]
    public void LeavingForAnotherSystem_GoneAfterTheFirstLeg()
    {
        NpcShipPath.Pose pose = At(portA, awayPort, 0.1f, 100f);
        Assert.IsTrue(pose.visible);
        Assert.That(Vector2.Distance(pose.position, new Vector2(0, -10)), Is.LessThan(1e-4f));
        Assert.IsFalse(At(portA, awayPort, 0.3f, 100f).visible);
    }

    [Test]
    public void OtherSystems_AreNeverSeen()
    {
        Assert.IsFalse(At(awayPort, awayPort, 1f).visible);
        Assert.IsFalse(At(portA, awayPort, 1f, 100f).visible); // arrived over there
    }

    [Test]
    public void ParkingOffset_IsSteadyAndWithinRadius()
    {
        Vector2 a = NpcShipPath.ParkingOffset("npc_001", 5f);
        Assert.AreEqual(a, NpcShipPath.ParkingOffset("npc_001", 5f));
        Assert.That(a.magnitude, Is.InRange(2.5f - 1e-4f, 5f + 1e-4f));
        Assert.AreNotEqual(a, NpcShipPath.ParkingOffset("npc_002", 5f));
    }
}
