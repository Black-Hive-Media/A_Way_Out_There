using NUnit.Framework;
using UnityEngine;

/// <summary>Edit Mode tests for the split-screen layout (step 11a).</summary>
public class SplitScreenTests
{
    [Test]
    public void OneShip_GetsTheWholeScreen()
    {
        Assert.AreEqual(new Rect(0, 0, 1, 1), SplitScreenLayout.ViewRect(0, 1));
        Assert.IsFalse(SplitScreenLayout.IsQuarter(1));
    }

    [Test]
    public void TwoShips_SplitLeftAndRight()
    {
        Assert.AreEqual(new Rect(0, 0, 0.5f, 1), SplitScreenLayout.ViewRect(0, 2));
        Assert.AreEqual(new Rect(0.5f, 0, 0.5f, 1), SplitScreenLayout.ViewRect(1, 2));
        Assert.IsFalse(SplitScreenLayout.IsQuarter(2));
    }

    [Test]
    public void ThreeOrFourShips_GetQuarters_ReadingLeftToRightTopFirst()
    {
        Assert.AreEqual(new Rect(0, 0.5f, 0.5f, 0.5f), SplitScreenLayout.ViewRect(0, 4));
        Assert.AreEqual(new Rect(0.5f, 0.5f, 0.5f, 0.5f), SplitScreenLayout.ViewRect(1, 4));
        Assert.AreEqual(new Rect(0, 0, 0.5f, 0.5f), SplitScreenLayout.ViewRect(2, 4));
        Assert.AreEqual(new Rect(0.5f, 0, 0.5f, 0.5f), SplitScreenLayout.ViewRect(3, 4));
        Assert.AreEqual(new Rect(0, 0, 0.5f, 0.5f), SplitScreenLayout.ViewRect(2, 3));
        Assert.IsTrue(SplitScreenLayout.IsQuarter(3));
    }
}
