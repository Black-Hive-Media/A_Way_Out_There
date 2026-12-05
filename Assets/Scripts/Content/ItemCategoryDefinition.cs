using UnityEngine;

/// <summary>
/// A kind of item (a row of item_categories.csv): Refinable, Medical, Ship Part... Each item's
/// category comes from its item type (CollectibleItem.CategoryId); this asset names it and says how
/// crews deal with it. Ids match the constants in ItemCategories.
/// </summary>
[CreateAssetMenu(fileName = "cat_new", menuName = "Content/Item Category")]
public class ItemCategoryDefinition : ContentDefinition
{
    /// <summary>What a crew does with items of this kind.</summary>
    public enum Handling
    {
        /// <summary>Bought and sold at markets.</summary>
        Trade,
        /// <summary>Carried to a destination under a delivery contract (Living Cargo).</summary>
        Deliver,
        /// <summary>Can be installed on a ship as a part, or sold (Ship Parts).</summary>
        Install,
    }

    public string displayName;
    public Handling handling = Handling.Trade;
    [TextArea] public string description;
}
