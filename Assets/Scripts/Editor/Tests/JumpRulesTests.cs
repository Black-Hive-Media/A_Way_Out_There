using NUnit.Framework;
using UnityEngine;

/// <summary>Edit Mode tests for Jump Ring travel and refuelling (step 16b).</summary>
public class JumpRulesTests
{
    private SolarSystemDefinition sol, near, far;
    private JumpRingDefinition ring;

    [SetUp]
    public void SetUp()
    {
        sol = MakeSystem(new Vector2(0, 0));
        near = MakeSystem(new Vector2(6, 8));   // 10 away
        far = MakeSystem(new Vector2(0, 25));   // 25 away
        ring = ScriptableObject.CreateInstance<JumpRingDefinition>();
        ring.system = sol;
        ring.links.Add(near);
        ring.links.Add(far);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(ring);
        Object.DestroyImmediate(sol);
        Object.DestroyImmediate(near);
        Object.DestroyImmediate(far);
    }

    private static SolarSystemDefinition MakeSystem(Vector2 at)
    {
        var s = ScriptableObject.CreateInstance<SolarSystemDefinition>();
        s.mapPosition = at;
        return s;
    }

    [Test]
    public void Jump_CostsFuelPerMapUnit_AndNeedsTheRangeAndTheFuel()
    {
        var options = JumpRules.Options(ring, jumpRange: 16f, fuel: 100f, fuelPerUnit: 2f);
        Assert.AreEqual(2, options.Count);

        Assert.AreSame(near, options[0].destination);
        Assert.AreEqual(10f, options[0].distance, 0.001f);
        Assert.AreEqual(20, options[0].fuelCost);
        Assert.IsTrue(options[0].CanJump);

        Assert.AreEqual(JumpBlock.OutOfRange, options[1].block, "a tier-1 Hyperdrive can't take the long link");
        Assert.IsTrue(JumpRules.Options(ring, 30f, 100f, 2f)[1].CanJump, "a longer-range Hyperdrive can");

        Assert.AreEqual(JumpBlock.NeedsFuel, JumpRules.Options(ring, 16f, 19f, 2f)[0].block);
        Assert.IsTrue(JumpRules.Options(ring, 16f, 20f, 2f)[0].CanJump, "exactly enough fuel is enough");
    }

    [Test]
    public void Refuel_FillsTheTank_OrAsMuchAsTheWalletPays()
    {
        Assert.AreEqual(60, JumpRules.RefuelUnits(fuel: 40f, fuelMax: 100f, credits: 500, pricePerUnit: 1f));
        Assert.AreEqual(25, JumpRules.RefuelUnits(40f, 100f, 25, 1f), "all the crew can afford");
        Assert.AreEqual(16, JumpRules.RefuelUnits(40f, 100f, 25, 1.5f));
        Assert.LessOrEqual(JumpRules.RefuelCost(16, 1.5f), 25, "never costs more than the wallet holds");
        Assert.AreEqual(0, JumpRules.RefuelUnits(100f, 100f, 500, 1f), "a full tank takes nothing");
        Assert.AreEqual(0, JumpRules.RefuelUnits(10f, 100f, 0, 1f), "no credits, no fuel");
    }
}
