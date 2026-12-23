using NUnit.Framework;

/// <summary>Edit Mode tests for the collapsible HUD's rules (step 9c).</summary>
public class HudRulesTests
{
    [Test]
    public void Button_CyclesFullCompactHidden_AndQuarterScreenSkipsFull()
    {
        Assert.AreEqual(HudMode.Compact, HudRules.Next(HudMode.Full, false));
        Assert.AreEqual(HudMode.Hidden, HudRules.Next(HudMode.Compact, false));
        Assert.AreEqual(HudMode.Full, HudRules.Next(HudMode.Hidden, false));

        Assert.AreEqual(HudMode.Hidden, HudRules.Next(HudMode.Compact, true));
        Assert.AreEqual(HudMode.Compact, HudRules.Next(HudMode.Hidden, true));
        Assert.AreEqual(HudMode.Compact, HudRules.Allowed(HudMode.Full, true));
    }

    [Test]
    public void Full_ShowsEverything_EvenWhenNothingIsHappening()
    {
        HudView v = HudRules.For(HudMode.Full, new HudSignals());
        Assert.IsTrue(v.statusBars && v.wallet && v.cargoSlots && v.holdFullBanner && v.heat && v.comms && v.commsFull);
        Assert.IsFalse(v.statusCompact || v.strip);
    }

    [Test]
    public void Compact_KeepsSpaceClearUntilSomethingHappens()
    {
        HudView quiet = HudRules.For(HudMode.Compact, new HudSignals());
        Assert.IsTrue(quiet.statusCompact && quiet.strip);
        Assert.IsFalse(quiet.statusBars || quiet.wallet || quiet.cargoSlots || quiet.heat || quiet.comms || quiet.holdFullBanner);

        HudView busy = HudRules.For(HudMode.Compact, new HudSignals { recentWear = true, recentHoldFull = true, beamInUse = true, commsTalking = true, deliveryAboard = true });
        Assert.IsTrue(busy.statusBars && busy.cargoSlots && busy.holdFullBanner && busy.heat && busy.comms && busy.delivery);
        Assert.IsFalse(busy.statusCompact || busy.commsFull);
    }

    [Test]
    public void Hidden_OnlyComms25PercentWarningsHeatAndFullHoldComeIn()
    {
        HudView worn = HudRules.For(HudMode.Hidden, new HudSignals { recentWear = true, deliveryAboard = true });
        Assert.IsFalse(worn.statusBars || worn.statusCompact || worn.strip || worn.cargoSlots || worn.holdFullBanner || worn.delivery);

        HudView full = HudRules.For(HudMode.Hidden, new HudSignals { recentHoldFull = true });
        Assert.IsTrue(full.holdFullBanner);
        Assert.IsFalse(full.cargoSlots);

        HudView warned = HudRules.For(HudMode.Hidden, new HudSignals { recentWear = true, recentWarning25 = true, beamInUse = true, hailOpen = true });
        Assert.IsTrue(warned.statusBars && warned.heat && warned.comms);
    }

    [Test]
    public void Minimap_ShowsInFullAndCompact_AndInHiddenOnlyWhileTheMapIsHeld()
    {
        Assert.IsTrue(HudRules.For(HudMode.Full, new HudSignals()).minimap);
        Assert.IsTrue(HudRules.For(HudMode.Compact, new HudSignals()).minimap);
        Assert.IsFalse(HudRules.For(HudMode.Hidden, new HudSignals()).minimap);
        Assert.IsTrue(HudRules.For(HudMode.Hidden, new HudSignals { mapOpen = true }).minimap);
    }

    [Test]
    public void Settings_RememberMode_AndFallBackToCompact()
    {
        Assert.AreEqual(HudMode.Compact, new PlayerSettings().HudMode);
        Assert.AreEqual(HudMode.Hidden, new PlayerSettings { hudMode = "Hidden" }.HudMode);
        Assert.AreEqual(HudMode.Compact, new PlayerSettings { hudMode = "Sideways" }.HudMode);
    }

    [Test]
    public void GoalTicker_ShowsInFullAndCompactWhileAGoalRuns_NotInHidden()
    {
        var running = new HudSignals { goalRunning = true };
        Assert.IsTrue(HudRules.For(HudMode.Full, running).goal);
        Assert.IsTrue(HudRules.For(HudMode.Compact, running).goal);
        Assert.IsFalse(HudRules.For(HudMode.Hidden, running).goal);
        Assert.IsFalse(HudRules.For(HudMode.Compact, new HudSignals()).goal);
    }
}
