using UnityEngine;

/// <summary>
/// A version of an item (a row of item_variants.csv), such as Glittering Gold or Dented Landing
/// Gear. It changes what the item is worth, how it looks, and the condition a found part has.
/// It doesn't change which market the item trades in: a port keeps one stock per item.
/// </summary>
[CreateAssetMenu(fileName = "var_new", menuName = "Content/Item Variant")]
public class ItemVariantDefinition : ContentDefinition
{
    [Tooltip("The item this is a version of.")]
    public CollectibleItem item;

    [Tooltip("Word put before the item's name, e.g. Glittering.")]
    public string displayName;

    [Tooltip("Multiplies what a port pays for it.")]
    [Min(0.01f)] public float valueMultiplier = 1f;

    [Tooltip("Percent of this item's finds that are this variant. The rest (100 minus all its variants) are plain.")]
    [Range(0, 100)] public float spawnPercent = 10f;

    [Tooltip("Condition a found one has, picked between these (0..1). Matters for ship parts.")]
    [Range(0, 1)] public float conditionMin = 1f;
    [Range(0, 1)] public float conditionMax = 1f;

    [Tooltip("This variant's own look in space. Empty = the item's sprite, tinted with Tint.")]
    public Sprite worldSprite;

    [Tooltip("This variant's picture in the cargo HUD. Empty = the item's icon.")]
    public Sprite icon;

    [Tooltip("Colour multiplied into the item's sprite when the variant has no World Sprite of its own. White = no change.")]
    public Color tint = Color.white;

    [Tooltip("A different look in space. Empty = the item's own visual.")]
    public GameObject prefabOverride;

    /// <summary>"Glittering Gold".</summary>
    public string NameFor(CollectibleItem forItem)
    {
        string baseName = forItem != null && !string.IsNullOrWhiteSpace(forItem.itemName) ? forItem.itemName : (forItem != null ? forItem.name : "");
        return string.IsNullOrWhiteSpace(displayName) ? baseName : $"{displayName} {baseName}";
    }

    public float PickCondition(System.Random rng)
    {
        float lo = Mathf.Min(conditionMin, conditionMax);
        float hi = Mathf.Max(conditionMin, conditionMax);
        return lo + (float)rng.NextDouble() * (hi - lo);
    }
}
