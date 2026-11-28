using System;

/// <summary>
/// Live market state for one item at one port: a row of the save's PortMarket table. Static
/// settings stay in PortDemandDefinition. Rows are made the first time an item is priced at a
/// port, starting at the demand's target stock.
/// </summary>
[Serializable]
public class PortMarketRow
{
    public string portId = "";
    public string itemId = "";
    /// <summary>Units in stock. Fractional so production and consumption (step 7) can add part-units.</summary>
    public float stock;
    /// <summary>The port's buy price after the last change (for display and the inspector).</summary>
    public int lastPrice;
    /// <summary>
    /// The mid price shown now. Trades move it at once by the change they cause; the economy tick
    /// moves it toward the stock-based price by at most max_price_step. 0 = not set (use the formula).
    /// </summary>
    public float mid;
}

/// <summary>One item a port sells, with today's price.</summary>
public struct MarketListing
{
    public CollectibleItem item;
    public int price;
    public int stock;
    public bool InStock => stock >= 1;
}

public enum BuyResult
{
    Bought,
    NoShip,
    NotSoldHere,
    OutOfStock,
    NoRoom,
    NotEnoughCredits,
}
