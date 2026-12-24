using UnityEngine;

/// <summary>What an NPC does at each port.</summary>
public enum NpcRole
{
    /// <summary>Sells and buys goods for a profit.</summary>
    Trader,
    /// <summary>Carries passengers from port delivery boards; never trades goods.</summary>
    Shuttle,
}

/// <summary>
/// A kind of NPC trader (a row of npc_archetypes.csv). The economy tick keeps Population of each
/// alive, within Economy Settings' caps. Their live state is NpcTraderState in the save.
/// </summary>
[CreateAssetMenu(fileName = "npc_new", menuName = "Content/NPC Trader Archetype")]
public class NpcTraderArchetype : ContentDefinition
{
    public string displayName;

    [Tooltip("Trader: buys and sells goods. Shuttle: carries passengers from port delivery boards and never trades.")]
    public NpcRole role = NpcRole.Trader;

    [Tooltip("Names given to traders of this kind; each new trader takes one not already in use if it can.")]
    public string[] namePool = new string[0];

    [Tooltip("Hold size; for a Shuttle, its passenger seats.")]
    [Min(1)] public int cargoUnits = 8;

    [Tooltip("World units per sim second. Trip time = distance ÷ speed.")]
    [Min(0.01f)] public float speed = 5f;

    [Tooltip("ItemCategories ids this trader deals in (cat_refinable, cat_medical...). Empty = everything.")]
    public string[] allowedCategories = new string[0];

    [Tooltip("Systems this trader starts in. Empty = any system with a port.")]
    public SolarSystemDefinition[] homeSystems = new SolarSystemDefinition[0];

    [Tooltip("Lowest profit over cost it trades at. 0 = Economy Settings' NPC Min Profit Margin.")]
    [Range(0, 2)] public float minProfitMargin = 0f;

    [Tooltip("Wallet cap. 0 = Economy Settings' NPC Max Credits.")]
    [Min(0)] public int maxCredits = 0;

    [Min(0)] public int startingCredits = 500;

    [Tooltip("How many traders of this kind to keep in the universe.")]
    [Min(0)] public int population = 1;

    [Tooltip("Key for its comms personality (docking replies, step 12-13).")]
    public string personalityKey;

    [Header("Visible ship")]
    [Tooltip("Top-down sprite, nose up, shown when one of these flies in a player's system.")]
    public Sprite shipSprite;

    [Tooltip("Scale of the ship sprite (1 = as imported).")]
    [Min(0.05f)] public float shipScale = 1f;

    public bool Allows(CollectibleItem item)
    {
        if (item == null)
            return false;
        if (allowedCategories == null || allowedCategories.Length == 0)
            return true;
        foreach (string category in allowedCategories)
            if (category == item.CategoryId)
                return true;
        return false;
    }
}
