using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Item content lookups the game needs while playing: which item a source spawns (ItemSpawn),
/// which variant a find is (ItemVariant), and an item's name and price multiplier. Built once from
/// the ContentDatabase; owned by GameSession (GameSession.Items).
/// </summary>
public sealed class ItemCatalog
{
    private readonly ContentDatabase content;
    private readonly Dictionary<CollectibleItem, List<ItemVariantDefinition>> variantsByItem = new Dictionary<CollectibleItem, List<ItemVariantDefinition>>();
    private readonly List<ItemSpawnDefinition> spawns = new List<ItemSpawnDefinition>();
    private readonly System.Random rng;

    private static readonly List<ItemVariantDefinition> NoVariants = new List<ItemVariantDefinition>();

    /// <param name="seed">Random seed for spawn and variant picks (0 = from the clock).</param>
    public ItemCatalog(ContentDatabase content, int seed = 0)
    {
        this.content = content;
        rng = seed != 0 ? new System.Random(seed) : new System.Random();
        if (content == null)
            return;

        foreach (ItemVariantDefinition v in content.All<ItemVariantDefinition>())
        {
            if (v == null || v.item == null)
                continue;
            if (!variantsByItem.TryGetValue(v.item, out List<ItemVariantDefinition> list))
                variantsByItem[v.item] = list = new List<ItemVariantDefinition>();
            list.Add(v);
        }
        foreach (List<ItemVariantDefinition> list in variantsByItem.Values)
            list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id)); // stable order keeps seeded picks repeatable

        foreach (ItemSpawnDefinition s in content.All<ItemSpawnDefinition>())
            if (s != null && s.item != null && s.weight > 0)
                spawns.Add(s);
        spawns.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
    }

    public IReadOnlyList<ItemVariantDefinition> VariantsOf(CollectibleItem item) =>
        item != null && variantsByItem.TryGetValue(item, out List<ItemVariantDefinition> list) ? list : NoVariants;

    // ---------------------------------------------------------------- Spawning

    /// <summary>
    /// An item for this system and source, picked by weight among the rules a laser of laserTier can
    /// get (use 1 for debris). Null if no rule fits.
    /// </summary>
    public CollectibleItem PickSpawn(string systemId, ItemSpawnDefinition.Source source, int laserTier)
    {
        int total = 0;
        foreach (ItemSpawnDefinition s in spawns)
            if (Fits(s, systemId, source, laserTier))
                total += s.weight;
        if (total <= 0)
            return null;

        int roll = rng.Next(total);
        foreach (ItemSpawnDefinition s in spawns)
        {
            if (!Fits(s, systemId, source, laserTier))
                continue;
            if (roll < s.weight)
                return s.item;
            roll -= s.weight;
        }
        return null;
    }

    /// <summary>Every item a source can give in this system (any laser tier).</summary>
    public IEnumerable<CollectibleItem> ItemsFrom(string systemId, ItemSpawnDefinition.Source source)
    {
        foreach (ItemSpawnDefinition s in spawns)
            if (s.source == source && (s.system == null || s.system.Id == systemId) && Active(s))
                yield return s.item;
    }

    private bool Fits(ItemSpawnDefinition s, string systemId, ItemSpawnDefinition.Source source, int laserTier) =>
        s.source == source && s.minLaserTier <= Mathf.Max(1, laserTier) && (s.system == null || s.system.Id == systemId) && Active(s);

    /// <summary>
    /// Answers whether a community goal (by template id) is running. Spawn rules tied to a goal only
    /// spawn while it runs; with no answer set, they never do.
    /// </summary>
    public System.Func<string, bool> GoalRunning { get; set; }

    private bool Active(ItemSpawnDefinition s) => s.goal == null || (GoalRunning != null && GoalRunning(s.goal.Id));

    /// <summary>Every spawn rule, for explaining where items come from (the goal details).</summary>
    public IReadOnlyList<ItemSpawnDefinition> Spawns => spawns;

    // ---------------------------------------------------------------- Variants

    /// <summary>
    /// Which version of the item a find is: each variant has its spawnPercent chance; the rest are
    /// plain (null). If an item's variants add up to more than 100%, they share the 100% by weight.
    /// </summary>
    public ItemVariantDefinition PickVariant(CollectibleItem item)
    {
        IReadOnlyList<ItemVariantDefinition> variants = VariantsOf(item);
        if (variants.Count == 0)
            return null;
        float sum = 0f;
        foreach (ItemVariantDefinition v in variants)
            sum += Mathf.Max(0f, v.spawnPercent);
        float roll = (float)rng.NextDouble() * Mathf.Max(100f, sum);
        foreach (ItemVariantDefinition v in variants)
        {
            float share = Mathf.Max(0f, v.spawnPercent);
            if (roll < share)
                return v;
            roll -= share;
        }
        return null;
    }

    /// <summary>A found item's starting condition: from its variant's range, else 100%.</summary>
    public float PickCondition(ItemVariantDefinition variant) => variant != null ? variant.PickCondition(rng) : 1f;

    // ---------------------------------------------------------------- Instances

    public ItemVariantDefinition VariantOf(ItemInstance item)
    {
        if (item == null || string.IsNullOrEmpty(item.variantId) || content == null)
            return null;
        return content.TryGet(item.variantId, out ItemVariantDefinition variant) ? variant : null;
    }

    /// <summary>"Glittering Gold", or the item's own name.</summary>
    public string NameOf(ItemInstance item)
    {
        CollectibleItem definition = item != null ? item.Definition : null;
        ItemVariantDefinition variant = VariantOf(item);
        if (variant != null)
            return variant.NameFor(definition);
        if (definition != null)
            return string.IsNullOrWhiteSpace(definition.itemName) ? definition.name : definition.itemName;
        return item != null ? item.itemId : "";
    }

    /// <summary>The cargo HUD picture: the variant's icon, else the item's, else null.</summary>
    public Sprite IconOf(ItemInstance item)
    {
        ItemVariantDefinition variant = VariantOf(item);
        if (variant != null && variant.icon != null)
            return variant.icon;
        CollectibleItem definition = item != null ? item.Definition : null;
        return definition != null ? definition.icon : null;
    }

    /// <summary>The variant's price multiplier (1 for plain items).</summary>
    public float ValueMultiplier(ItemInstance item)
    {
        ItemVariantDefinition variant = VariantOf(item);
        return variant != null ? variant.valueMultiplier : 1f;
    }
}
