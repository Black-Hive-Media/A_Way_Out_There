using UnityEngine;

/// <summary>
/// How an NPC personality answers one kind of hail (a row of npc_replies.csv). Lines may use the
/// tokens {item}, {port} and {price}. Personality "default" answers for any personality with no row.
/// </summary>
[CreateAssetMenu(fileName = "reply_new", menuName = "Content/NPC Reply")]
public class NpcReplyDefinition : ContentDefinition
{
    public enum Kind
    {
        AnySalvage,
        AnyMining,
        /// <summary>Nothing worth recommending right now.</summary>
        NoTip,
    }

    public const string DefaultPersonality = "default";

    [Tooltip("An NPC archetype's personality_key (hauler_gruff...), or 'default'.")]
    public string personalityKey = DefaultPersonality;
    public Kind kind;
    [Tooltip("Variations; one is picked at random.")]
    public string[] lines = new string[0];

    /// <summary>A random line with its tokens filled in.</summary>
    public string Pick(System.Random rng, string item, string port, int price)
    {
        if (lines == null || lines.Length == 0)
            return "";
        string line = lines[rng.Next(lines.Length)];
        return line.Replace("{item}", item ?? "").Replace("{port}", port ?? "").Replace("{price}", price.ToString());
    }
}
