using UnityEngine;

/// <summary>
/// One quick-chat line a crew can send to another ship (a row of quick_chat.csv). Preset lines,
/// not typed text: controller-friendly and family-safe. Kind decides how the other ship answers.
/// </summary>
[CreateAssetMenu(fileName = "qc_new", menuName = "Content/Quick Chat Line")]
public class QuickChatDefinition : ContentDefinition
{
    public enum Kind
    {
        /// <summary>Asks for a tip on floating salvage; the reply names a port paying well for a debris item.</summary>
        AnySalvage,
        /// <summary>Asks for a tip on mining; the reply names a port paying well for something rocks drop.</summary>
        AnyMining,
        /// <summary>A friendly line for another crew (hello, thanks...); NPCs don't answer these yet.</summary>
        Chat,
    }

    [Tooltip("What the crew says.")]
    public string text;
    public Kind kind;
    [Tooltip("Position in the Hail menu (lower first).")]
    public int order;
}
