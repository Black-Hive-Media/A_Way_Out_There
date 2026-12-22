using NUnit.Framework;
using UnityEngine;

/// <summary>Edit Mode tests for the minimap's geometry (step 16a).</summary>
public class MinimapTests
{
    private static readonly Vector2 Half = new Vector2(100f, 100f);

    [Test]
    public void ToMap_PutsTheCentreInTheMiddle_AndTheRangeOnTheEdge()
    {
        Vector2 centre = new Vector2(10f, -5f);
        Assert.AreEqual(Vector2.zero, MinimapMath.ToMap(centre, centre, 50f, Half));
        Assert.AreEqual(new Vector2(100f, 0f), MinimapMath.ToMap(centre + new Vector2(50f, 0f), centre, 50f, Half));
        Assert.AreEqual(new Vector2(0f, -50f), MinimapMath.ToMap(centre + new Vector2(0f, -25f), centre, 50f, Half));
    }

    [Test]
    public void Inside_IsTrueWithinTheMapAndItsInset()
    {
        Assert.IsTrue(MinimapMath.Inside(new Vector2(90f, -90f), Half, 4f));
        Assert.IsFalse(MinimapMath.Inside(new Vector2(98f, 0f), Half, 4f));
        Assert.IsFalse(MinimapMath.Inside(new Vector2(0f, 300f), Half));
    }

    [Test]
    public void EdgeArrow_SitsOnTheEdge_PointingAtTheFarThing()
    {
        Vector2 edge = MinimapMath.EdgePoint(new Vector2(400f, 200f), Half, 10f, out float angle);
        Assert.AreEqual(90f, edge.x, 0.001f);
        Assert.AreEqual(45f, edge.y, 0.001f);
        Assert.AreEqual(Mathf.Atan2(200f, 400f) * Mathf.Rad2Deg, angle, 0.001f);

        Vector2 up = MinimapMath.EdgePoint(new Vector2(0f, 1000f), Half, 10f, out float upAngle);
        Assert.AreEqual(new Vector2(0f, 90f), up);
        Assert.AreEqual(90f, upAngle, 0.001f);
    }
}
