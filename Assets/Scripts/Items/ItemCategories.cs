/// <summary>
/// Item category ids. Each item subclass reports one; PortDemand rows and industries refer to
/// them. Each has an ItemCategory content asset (item_categories.csv) with its name and handling.
/// </summary>
public static class ItemCategories
{
    public const string Refinable = "cat_refinable";
    public const string Medical = "cat_medical";
    public const string FoodDrink = "cat_food_drink";
    public const string Tech = "cat_tech";
    public const string ShipPart = "cat_ship_part";
    public const string LivingCargo = "cat_living_cargo";
    /// <summary>What perishable goods become (Expired Medicine...). Ports buy it cheaply; none sell it.</summary>
    public const string Spoiled = "cat_spoiled";
    /// <summary>Wreckage that floats in a system while a cleanup goal runs (step 15).</summary>
    public const string SpaceJunk = "cat_space_junk";
}
