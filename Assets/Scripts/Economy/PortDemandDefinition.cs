using UnityEngine;

/// <summary>
/// Starting market settings for one item (or one item category) at one port: a row of
/// Assets/Data/Source/port_demand.csv. Live stock and price live in the save (PortMarketRow).
/// A port with the Buy service sells every item it has a demand row for. Items without a row are
/// still bought from players, at the default target stock and a ×1 price.
/// </summary>
[CreateAssetMenu(fileName = "dem_new", menuName = "Content/Port Demand")]
public class PortDemandDefinition : ContentDefinition
{
    public SpacePortDefinition port;

    [Tooltip("The item this row is for. Leave empty and set Category Id to cover a whole category.")]
    public CollectibleItem item;

    [Tooltip("Category id (cat_refinable, cat_medical, cat_ship_part, cat_living_cargo) when Item is empty. An item row beats a category row.")]
    public string categoryId = "";

    [Tooltip("port_mult in the price formula: above 1 the port pays (and charges) more for this item.")]
    [Min(0)] public float priceMultiplier = 1f;

    [Tooltip("The stock level at which the price is base value × multiplier. The market also starts at this stock.")]
    [Min(1)] public int targetStock = 20;

    [Tooltip("Stock stops growing here; sales still pay at least the price floor. 0 = Economy Settings' multiplier × target stock.")]
    [Min(0)] public int maxStock = 0;

    [Tooltip("Units produced per sim hour (used by the economy tick, step 7).")]
    [Min(0)] public float productionPerHour = 0f;

    [Tooltip("Units consumed per sim hour (used by the economy tick, step 7).")]
    [Min(0)] public float consumptionPerHour = 0f;

    public string PortId => port != null ? port.Id : "";
    public string ItemId => item != null ? item.Id : "";
    public bool IsCategoryRow => item == null && !string.IsNullOrEmpty(categoryId);
}
