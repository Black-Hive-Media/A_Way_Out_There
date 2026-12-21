using UnityEngine;

/// <summary>Who says a line (see GLOSSARY.md, Speaker). The speaking thing supplies its name.</summary>
public enum SpeakerKind
{
    ShipAI,
    PortControl,
    Trader,
    Passenger,
    OtherShip,
}

/// <summary>Where a line is heard. The comms panel colours the speaker's name by channel.</summary>
public enum DialogChannel
{
    /// <summary>Aboard your own ship: the Ship AI and passengers.</summary>
    ShipAI,
    /// <summary>A port talking to a crew.</summary>
    PortComms,
    /// <summary>NPC ships on open comms.</summary>
    OpenComms,
    /// <summary>Crews talking to each other.</summary>
    PlayerComms,
}

/// <summary>A line's tone. Any lines suit every Ship AI tone setting.</summary>
public enum DialogTone
{
    Any,
    Helpful,
    Cheeky,
}

/// <summary>
/// One row of dialog_lines.csv: what a kind of speaker says when something happens (its trigger key).
/// Lines may use {tokens} filled in when spoken: {ship}, {credits} and {system} always, and others
/// the caller passes ({port}, {item}, {price}, {other}, {name}...). Step 13a.
/// </summary>
[CreateAssetMenu(fileName = "dlg_new", menuName = "Content/Dialog Line")]
public class DialogLineDefinition : ContentDefinition
{
    [Tooltip("What makes it speak, e.g. CargoBayFull, DockYes, PortWelcome. Code names these in DialogTriggers.")]
    public string triggerKey = "";
    public SpeakerKind speakerKind;
    [Tooltip("A personality or passenger key (hauler_gruff, psg_cat...). Blank: anyone of this kind without lines of their own.")]
    public string speakerKey = "";
    public DialogChannel channel;
    [Tooltip("Ship AI lines only: picked to match each player's Helpful / Mixed / Cheeky setting.")]
    public DialogTone tone;
    [Tooltip("Variations; one is picked at random.")]
    public string[] lines = new string[0];
    [Tooltip("How likely this row is against other rows that match, relative to their weight.")]
    [Min(0f)] public float weight = 1f;
    [Tooltip("Seconds before the same crew hears this row again (0: no wait).")]
    [Min(0f)] public float cooldownSeconds;
    [Tooltip("Only in this system (blank: anywhere).")]
    public string systemId = "";
    [Tooltip("Only at or from this port (blank: anywhere).")]
    public string portId = "";
}
