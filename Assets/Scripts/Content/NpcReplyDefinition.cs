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
        /// <summary>Says yes to a crew's dock request (step 12b).</summary>
        DockYes,
        /// <summary>Asks a nearby crew to dock and trade.</summary>
        DockAsk,
        /// <summary>Accepts a crew's offer.</summary>
        Deal,
        /// <summary>A crew's asking price is too high; {price} is the most it would pay.</summary>
        PayLess,
        /// <summary>A crew offers too little for its cargo; {price} is the least it would take.</summary>
        WantMore,
        /// <summary>Doesn't carry that kind of cargo ({item}).</summary>
        CantCarry,
        /// <summary>Thanks a crew for a gift.</summary>
        GiftThanks,
        /// <summary>Answers a friendly quick-chat line.</summary>
        Chat,
        /// <summary>Says goodbye on undocking.</summary>
        Bye,
    }

    public const string DefaultPersonality = "default";

    [Tooltip("An NPC archetype's personality_key (hauler_gruff...), or 'default'.")]
    public string personalityKey = DefaultPersonality;
    public Kind kind;
    [Tooltip("Variations; one is picked at random.")]
    public string[] lines = new string[0];

    /// <summary>A random line with its tokens filled in.</summary>
    /// <summary>The personality's reply for this kind, else the default personality's, else null.</summary>
    public static NpcReplyDefinition Find(ContentDatabase content, string personality, Kind kind)
    {
        NpcReplyDefinition fallback = null;
        foreach (NpcReplyDefinition r in content.All<NpcReplyDefinition>())
        {
            if (r.kind != kind)
                continue;
            if (r.personalityKey == personality)
                return r;
            if (r.personalityKey == DefaultPersonality)
                fallback = r;
        }
        return fallback;
    }

    public string Pick(System.Random rng, string item, string port, int price)
    {
        if (lines == null || lines.Length == 0)
            return "";
        string line = lines[rng.Next(lines.Length)];
        return line.Replace("{item}", item ?? "").Replace("{port}", port ?? "").Replace("{price}", price.ToString());
    }
}
