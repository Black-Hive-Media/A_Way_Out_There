using System;

/// <summary>
/// The price formula from Docs/DataDesign.md ("Economy simulation"), as pure functions.
/// mid = clamp(base × variant_mult × port_mult × r^-e, min_price, max_price), r = stock ÷ target.
/// The port sells at mid × (1 + spread) and buys at mid × (1 − spread), never below min_price.
/// </summary>
public static class MarketMath
{
    /// <summary>Smallest stock ratio used, so an empty port gives the ceiling instead of infinity.</summary>
    public const float MinStockRatio = 0.01f;

    public static int MinPrice(CollectibleItem item, EconomySettings settings)
    {
        if (item == null) return 0;
        return item.minPrice > 0 ? item.minPrice : Math.Max(1, Round(item.baseValue * settings.minPriceRate));
    }

    public static int MaxPrice(CollectibleItem item, EconomySettings settings)
    {
        if (item == null) return 0;
        int max = item.maxPrice > 0 ? item.maxPrice : Round(item.baseValue * settings.maxPriceRate);
        return Math.Max(max, MinPrice(item, settings));
    }

    /// <summary>Mid price before the spread.</summary>
    public static float Mid(float baseValue, float variantMultiplier, float portMultiplier,
        float stock, float targetStock, float elasticity, int minPrice, int maxPrice)
    {
        float ratio = Math.Max(stock / Math.Max(targetStock, 1f), MinStockRatio);
        float mid = baseValue * variantMultiplier * portMultiplier * (float)Math.Pow(ratio, -elasticity);
        return Clamp(mid, minPrice, Math.Max(minPrice, maxPrice));
    }

    /// <summary>What the port pays a player for one unit: mid × (1 − spread), at least the floor.</summary>
    public static int PortBuyPrice(float mid, float spread, int minPrice) =>
        Math.Max(minPrice, Round(mid * (1f - spread)));

    /// <summary>What the port charges a player for one unit: mid × (1 + spread), always above its buy price.</summary>
    public static int PortSellPrice(float mid, float spread, int minPrice) =>
        Math.Max(PortBuyPrice(mid, spread, minPrice) + 1, Round(mid * (1f + spread)));

    /// <summary>
    /// Buyback rule: an item sold back to the port it was bought at pays the lower of the normal
    /// price and purchase price × (1 − discount). Applies forever.
    /// </summary>
    public static int BuybackPrice(int portBuyPrice, int purchasePrice, float buybackDiscount) =>
        Math.Max(0, Math.Min(portBuyPrice, (int)Math.Floor(purchasePrice * (1.0 - buybackDiscount) + FloorTolerance)));

    /// <summary>0.15f isn't exact in binary, so 100 × (1 − 0.15f) is 84.99999...; this keeps it 85.</summary>
    private const double FloorTolerance = 1e-4;

    private static int Round(float value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    private static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
}
