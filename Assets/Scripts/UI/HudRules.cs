using System;

/// <summary>How much of a crew's flight HUD is on screen (see GLOSSARY.md, HUD mode).</summary>
public enum HudMode
{
    Full,
    Compact,
    Hidden,
}

/// <summary>What is happening right now that may bring a HUD piece in.</summary>
public struct HudSignals
{
    /// <summary>The hull or a part took wear in the last few seconds.</summary>
    public bool recentWear;
    /// <summary>Something dropped through 25% Condition in the last few seconds.</summary>
    public bool recentWarning25;
    /// <summary>The hold became full, or turned an item away for lack of room, in the last few seconds.</summary>
    public bool recentHoldFull;
    /// <summary>The tractor beam is out or still has heat.</summary>
    public bool beamInUse;
    /// <summary>A comms line is typing or has just finished.</summary>
    public bool commsTalking;
    public bool hailOpen;
    /// <summary>A passenger is aboard under a delivery contract.</summary>
    public bool deliveryAboard;
    /// <summary>The player is holding the map button for the big system map.</summary>
    public bool mapOpen;
    /// <summary>A community goal is on the board (step 15).</summary>
    public bool goalRunning;
}

/// <summary>Which HUD pieces are on screen.</summary>
public struct HudView
{
    public bool statusBars;
    public bool statusCompact;
    public bool wallet;
    public bool strip;
    public bool cargoSlots;
    public bool holdFullBanner;
    public bool heat;
    public bool comms;
    /// <summary>Comms shows its history and Hail button, not just the current line.</summary>
    public bool commsFull;
    /// <summary>Who is aboard, where to, and the bonus countdown.</summary>
    public bool delivery;
    /// <summary>The minimap (step 16a).</summary>
    public bool minimap;
    /// <summary>The community goal ticker (step 15).</summary>
    public bool goal;
}

/// <summary>The HUD's rules (Docs/DataDesign.md, Collapsible HUD), kept free of Unity so tests can read them.</summary>
public static class HudRules
{
    public const HudMode FirstMode = HudMode.Compact;

    public static HudView For(HudMode mode, HudSignals s)
    {
        switch (mode)
        {
            case HudMode.Full:
                return new HudView
                {
                    statusBars = true,
                    wallet = true,
                    cargoSlots = true,
                    holdFullBanner = true,
                    heat = true,
                    comms = true,
                    commsFull = true,
                    delivery = s.deliveryAboard,
                    minimap = true,
                    goal = s.goalRunning,
                };
            case HudMode.Compact:
                return new HudView
                {
                    statusBars = s.recentWear,
                    statusCompact = !s.recentWear,
                    strip = true,
                    cargoSlots = s.recentHoldFull,
                    holdFullBanner = s.recentHoldFull,
                    heat = s.beamInUse,
                    comms = s.commsTalking || s.hailOpen,
                    delivery = s.deliveryAboard,
                    minimap = true,
                    goal = s.goalRunning,
                };
            default:
                return new HudView
                {
                    statusBars = s.recentWarning25,
                    holdFullBanner = s.recentHoldFull,
                    heat = s.beamInUse,
                    comms = s.commsTalking || s.hailOpen,
                    minimap = s.mapOpen,
                };
        }
    }

    /// <summary>The mode after a press of the HUD button. A quarter screen has no room for Full.</summary>
    public static HudMode Next(HudMode mode, bool quarterScreen)
    {
        if (quarterScreen)
            return mode == HudMode.Compact ? HudMode.Hidden : HudMode.Compact;
        return mode switch
        {
            HudMode.Full => HudMode.Compact,
            HudMode.Compact => HudMode.Hidden,
            _ => HudMode.Full,
        };
    }

    /// <summary>A remembered mode made valid for this screen (Full becomes Compact in a quarter screen).</summary>
    public static HudMode Allowed(HudMode mode, bool quarterScreen) =>
        quarterScreen && mode == HudMode.Full ? HudMode.Compact : mode;
}

/// <summary>One player's options, saved through ISaveStorage.WriteSettings apart from save slots.</summary>
[Serializable]
public class PlayerSettings
{
    public int version = 1;
    public string hudMode = HudRules.FirstMode.ToString();
    /// <summary>The player's Ship AI tone (step 13a): Helpful, Mixed or Cheeky.</summary>
    public string shipAiTone = ShipAiTone.Mixed.ToString();

    public HudMode HudMode =>
        Enum.TryParse(hudMode, out HudMode mode) && Enum.IsDefined(typeof(HudMode), mode) ? mode : HudRules.FirstMode;

    public ShipAiTone ShipAiTone =>
        Enum.TryParse(shipAiTone, out ShipAiTone tone) && Enum.IsDefined(typeof(ShipAiTone), tone) ? tone : ShipAiTone.Mixed;

    public static string FileNameFor(int playerIndex) => $"player_{playerIndex}";
}
