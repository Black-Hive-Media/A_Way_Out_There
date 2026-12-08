using NUnit.Framework;

/// <summary>Edit Mode tests for the flight HUD's condition colours.</summary>
public class ShipHudTests
{
    [Test]
    public void ConditionBands_GoodAbove50_WornAt50_BadAt25()
    {
        Assert.AreEqual(ShipHud.Band.Good, ShipHud.BandFor(1f));
        Assert.AreEqual(ShipHud.Band.Good, ShipHud.BandFor(0.51f));
        Assert.AreEqual(ShipHud.Band.Worn, ShipHud.BandFor(0.5f));
        Assert.AreEqual(ShipHud.Band.Worn, ShipHud.BandFor(0.26f));
        Assert.AreEqual(ShipHud.Band.Bad, ShipHud.BandFor(0.25f));
        Assert.AreEqual(ShipHud.Band.Bad, ShipHud.BandFor(0f));
    }
}
