using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Edit Mode tests for crew seats (step 11b).</summary>
public class CrewSeatTests
{
    private static List<SeatChoice> Options(bool[] joined, bool[] coPilot) => CrewSeats.Options(joined, coPilot);

    [Test]
    public void ASecondPlayer_CanTakeANewShip_OrCoPilotOnShip1()
    {
        List<SeatChoice> options = Options(new[] { true, false, false, false }, new[] { false, false, false, false });

        Assert.AreEqual(2, options.Count);
        Assert.AreEqual("New ship", options[0].Label);
        Assert.AreEqual(1, options[0].ship, "the next hidden slot");
        Assert.AreEqual("Co-pilot on Ship 1", options[1].Label);
        Assert.AreEqual(0, options[1].ship);
    }

    [Test]
    public void ATakenCoPilotSeat_IsNotOffered()
    {
        List<SeatChoice> options = Options(new[] { true, true, false, false }, new[] { true, false, false, false });

        Assert.AreEqual(2, options.Count);
        Assert.AreEqual(SeatRole.Pilot, options[0].role);
        Assert.AreEqual("Co-pilot on Ship 2", options[1].Label);
    }

    [Test]
    public void WithEveryShipFlying_OnlyCoPilotSeatsAreOffered()
    {
        List<SeatChoice> options = Options(new[] { true, true, true, true }, new[] { false, true, true, false });

        Assert.AreEqual(2, options.Count);
        Assert.AreEqual(SeatRole.CoPilot, options[0].role);
        Assert.AreEqual(0, options[0].ship);
        Assert.AreEqual(3, options[1].ship);
    }

    [Test]
    public void AFullCrew_OffersNothing()
    {
        Assert.AreEqual(0, Options(new[] { true, true }, new[] { true, true }).Count);
    }

    [Test]
    public void StickAim_PrefersTheLookStick_ThenTheMoveStick_AndIgnoresSmallPushes()
    {
        Assert.IsTrue(CoPilotSeat.StickAim(new Vector2(0, 1), new Vector2(1, 0), 0.35f, out Vector2 dir));
        Assert.AreEqual(Vector2.up, dir);

        Assert.IsTrue(CoPilotSeat.StickAim(new Vector2(0.1f, 0), new Vector2(-0.8f, 0), 0.35f, out dir));
        Assert.AreEqual(Vector2.left, dir);

        Assert.IsFalse(CoPilotSeat.StickAim(new Vector2(0.1f, 0.1f), new Vector2(0, -0.2f), 0.35f, out _));
    }
}
