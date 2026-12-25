using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Port markets: prices from stock against target (MarketMath), buying and selling one unit at a
/// time, and the buyback rule. Market state lives in UniverseState.markets, so it is saved and
/// shared by every ship in the universe: one ship's sales move prices for the others.
/// Ship-to-ship trades never come through here (they don't change port markets).
/// </summary>
public class MarketService
{
    private readonly Func<UniverseState> universe;
    private readonly ContentDatabase content;

    private Dictionary<(string port, string item), PortDemandDefinition> itemDemand;
    private Dictionary<(string port, string category), PortDemandDefinition> categoryDemand;

    public EconomySettings Settings { get; }

    /// <summary>
    /// Extra price multiplier for an item at a port (active market events). Set by the economy
    /// simulation; null = none.
    /// </summary>
    public Func<string, CollectibleItem, float> PriceModifier { get; set; }

    public ContentDatabase Content => content;

    /// <summary>Price multiplier for an instance's variant (Glittering Gold pays more). Null = 1.</summary>
    public Func<ItemInstance, float> VariantMultiplier { get; set; }

    /// <summary>Extra a port pays for an item when it buys (a community goal's SellBonus perk). Null = 1.</summary>
    public Func<string, CollectibleItem, float> SaleBonus { get; set; }

    public MarketService(Func<UniverseState> universe, ContentDatabase content, EconomySettings settings)
    {
        this.universe = universe ?? throw new ArgumentNullException(nameof(universe));
        this.content = content;
        Settings = settings != null ? settings : EconomySettings.CreateDefaults();
    }

    /// <summary>The settings asset with id eco_default in the database, or built-in defaults (with a warning).</summary>
    public static EconomySettings FindSettings(ContentDatabase content)
    {
        if (content != null)
        {
            if (content.TryGet(EconomySettings.DefaultId, out EconomySettings byId))
                return byId;
            IReadOnlyList<EconomySettings> any = content.All<EconomySettings>();
            if (any.Count > 0)
                return any[0];
        }
        Debug.LogWarning($"[Market] No EconomySettings '{EconomySettings.DefaultId}' in the ContentDatabase; using built-in defaults. Run Tools > Content > Rebuild Content Database.");
        return EconomySettings.CreateDefaults();
    }

    private List<PortMarketRow> Rows
    {
        get
        {
            UniverseState u = universe();
            return u.markets ??= new List<PortMarketRow>();
        }
    }

    // ---------------------------------------------------------------- Demand

    /// <summary>The demand row for this item at this port: an item row first, else a category row, else null.</summary>
    public PortDemandDefinition FindDemand(string portId, CollectibleItem item)
    {
        if (item == null || string.IsNullOrEmpty(portId))
            return null;
        BuildDemandIndex();
        if (itemDemand.TryGetValue((portId, item.Id), out PortDemandDefinition byItem))
            return byItem;
        if (categoryDemand.TryGetValue((portId, item.CategoryId), out PortDemandDefinition byCategory))
            return byCategory;
        return null;
    }

    private void BuildDemandIndex()
    {
        if (itemDemand != null)
            return;
        itemDemand = new Dictionary<(string, string), PortDemandDefinition>();
        categoryDemand = new Dictionary<(string, string), PortDemandDefinition>();
        if (content == null)
            return;

        foreach (PortDemandDefinition demand in content.All<PortDemandDefinition>())
        {
            if (demand == null || string.IsNullOrEmpty(demand.PortId))
                continue;
            if (demand.item != null)
            {
                if (!itemDemand.ContainsKey((demand.PortId, demand.ItemId)))
                    itemDemand.Add((demand.PortId, demand.ItemId), demand);
                else
                    Debug.LogWarning($"[Market] Two demand rows for {demand.ItemId} at {demand.PortId}; using the first. Check {demand.Id}.", demand);
            }
            else if (demand.IsCategoryRow && !categoryDemand.ContainsKey((demand.PortId, demand.categoryId)))
            {
                categoryDemand.Add((demand.PortId, demand.categoryId), demand);
            }
        }
    }

    public int TargetStock(PortDemandDefinition demand) => demand != null ? demand.targetStock : Settings.defaultTargetStock;

    public int MaxStock(PortDemandDefinition demand)
    {
        if (demand != null && demand.maxStock > 0)
            return demand.maxStock;
        return Mathf.CeilToInt(TargetStock(demand) * Settings.maxStockMultiplier);
    }

    // ---------------------------------------------------------------- Rows and prices

    /// <summary>The market row for this item at this port, made at the target stock if it doesn't exist yet.</summary>
    public PortMarketRow GetRow(string portId, CollectibleItem item)
    {
        string itemId = item != null ? item.Id : "";
        List<PortMarketRow> rows = Rows;
        foreach (PortMarketRow existing in rows)
            if (existing.portId == portId && existing.itemId == itemId)
                return existing;

        var row = new PortMarketRow { portId = portId ?? "", itemId = itemId, stock = TargetStock(FindDemand(portId, item)) };
        rows.Add(row);
        row.mid = RawMidPrice(portId, item);
        row.lastPrice = PortBuyPrice(portId, item);
        return row;
    }

    /// <summary>The row if it exists, without making one.</summary>
    public PortMarketRow PeekRow(string portId, string itemId)
    {
        foreach (PortMarketRow row in Rows)
            if (row.portId == portId && row.itemId == itemId)
                return row;
        return null;
    }

    /// <summary>The mid price the stock calls for right now (formula only, before the tick's step limit).</summary>
    public float RawMidPrice(string portId, CollectibleItem item)
    {
        if (item == null)
            return 0;
        PortDemandDefinition demand = FindDemand(portId, item);
        PortMarketRow row = PeekRow(portId, item.Id);
        float stock = row != null ? row.stock : TargetStock(demand);
        float portMultiplier = demand != null ? demand.priceMultiplier : 1f;
        if (PriceModifier != null)
            portMultiplier *= PriceModifier(portId, item);
        return MarketMath.Mid(item.baseValue, 1f, portMultiplier,
            stock, TargetStock(demand), Settings.elasticity,
            MarketMath.MinPrice(item, Settings), MarketMath.MaxPrice(item, Settings));
    }

    /// <summary>The mid price shown now: the row's smoothed price, or the formula if there's no row yet.</summary>
    public float MidPrice(string portId, CollectibleItem item)
    {
        if (item == null)
            return 0;
        PortMarketRow row = PeekRow(portId, item.Id);
        if (row == null || row.mid <= 0)
            return RawMidPrice(portId, item);
        return Mathf.Clamp(row.mid, MarketMath.MinPrice(item, Settings), MarketMath.MaxPrice(item, Settings));
    }

    /// <summary>
    /// A trade's stock change: the shown price moves at once by exactly the change it causes, so
    /// every unit is repriced (the tick's step limit only smooths production, NPCs and events).
    /// </summary>
    private void ChangeStockByTrade(string portId, CollectibleItem item, float delta)
    {
        PortMarketRow row = GetRow(portId, item);
        float before = RawMidPrice(portId, item);
        row.stock = Mathf.Clamp(row.stock + delta, 0f, Mathf.Max(row.stock, MaxStock(FindDemand(portId, item))));
        float after = RawMidPrice(portId, item);
        if (row.mid <= 0)
            row.mid = before;
        row.mid = Mathf.Clamp(row.mid + (after - before), MarketMath.MinPrice(item, Settings), MarketMath.MaxPrice(item, Settings));
        row.lastPrice = PortBuyPrice(portId, item);
    }

    /// <summary>The tick's price step: moves the shown price toward the formula by at most max_price_step.</summary>
    public void StepPrice(PortMarketRow row, CollectibleItem item)
    {
        if (row == null || item == null)
            return;
        float target = RawMidPrice(row.portId, item);
        float step = item.maxPriceStep > 0 ? item.maxPriceStep : Mathf.Max(0.01f, item.baseValue * Settings.maxPriceStepRate);
        if (row.mid <= 0)
            row.mid = target;
        row.mid = Mathf.MoveTowards(row.mid, target, step);
        row.lastPrice = PortBuyPrice(row.portId, item);
    }

    /// <summary>What this port pays a player for one unit right now.</summary>
    public int PortBuyPrice(string portId, CollectibleItem item) =>
        item == null ? 0 : MarketMath.PortBuyPrice(MidPrice(portId, item), Settings.spread, MarketMath.MinPrice(item, Settings));

    /// <summary>What this port charges a player for one unit right now.</summary>
    public int PortSellPrice(string portId, CollectibleItem item) =>
        item == null ? 0 : MarketMath.PortSellPrice(MidPrice(portId, item), Settings.spread, MarketMath.MinPrice(item, Settings));

    /// <summary>True if this instance was bought at this port, so the buyback rule caps its price.</summary>
    public static bool IsBuyback(string portId, ItemInstance instance) =>
        instance != null && !string.IsNullOrEmpty(portId) && instance.purchasedPortId == portId;

    /// <summary>What selling this instance here pays now: the port's buy price, capped by the buyback rule.</summary>
    public int QuoteSale(string portId, ItemInstance instance)
    {
        CollectibleItem item = instance != null ? instance.Resolve(content) : null;
        if (item == null)
            return 0;
        int price = PortBuyPrice(portId, item);
        float variant = VariantMultiplier != null ? VariantMultiplier(instance) : 1f;
        if (!Mathf.Approximately(variant, 1f))
            price = Mathf.Max(1, Mathf.RoundToInt(price * variant));
        float bonus = SaleBonus != null ? SaleBonus(portId, item) : 1f;
        if (!Mathf.Approximately(bonus, 1f))
            price = Mathf.Max(1, Mathf.RoundToInt(price * bonus));
        if (IsBuyback(portId, instance))
            price = MarketMath.BuybackPrice(price, instance.purchasePrice, Settings.buybackDiscount);
        return price;
    }

    // ---------------------------------------------------------------- Listings

    /// <summary>Every item this port sells (it has a demand row for it), cheapest first.</summary>
    public List<MarketListing> Listings(string portId)
    {
        var listings = new List<MarketListing>();
        if (content == null || string.IsNullOrEmpty(portId))
            return listings;
        BuildDemandIndex();

        foreach (CollectibleItem item in content.All<CollectibleItem>())
        {
            if (item == null || string.IsNullOrEmpty(item.Id) || FindDemand(portId, item) == null)
                continue;
            PortMarketRow row = GetRow(portId, item);
            listings.Add(new MarketListing { item = item, price = PortSellPrice(portId, item), stock = Mathf.FloorToInt(row.stock) });
        }
        listings.Sort((a, b) => a.price != b.price ? a.price.CompareTo(b.price) : string.CompareOrdinal(a.item.Id, b.item.Id));
        return listings;
    }

    public bool SellsItem(string portId, CollectibleItem item) => FindDemand(portId, item) != null;

    // ---------------------------------------------------------------- Trades (no ship)

    /// <summary>
    /// The port takes one unit of this instance: pays the quote, adds it to stock (up to max stock;
    /// past that the item still sells at the floor), and writes a Sold ledger row. Returns the price.
    /// </summary>
    public int RecordSale(string portId, ItemInstance instance, string fromShipId, string npcId = "")
    {
        CollectibleItem item = instance != null ? instance.Resolve(content) : null;
        if (item == null)
        {
            Debug.LogWarning($"[Market] Sold {instance} for 0: its item isn't in the ContentDatabase.");
            Ledger(LedgerEvent.Sold, instance, fromShipId, "", portId, 0, npcId);
            return 0;
        }

        int price = QuoteSale(portId, instance);
        ChangeStockByTrade(portId, item, +1f);
        Ledger(LedgerEvent.Sold, instance, fromShipId, "", portId, price, npcId);
        return price;
    }

    /// <summary>Why a purchase would fail, or Bought if it can go ahead. Doesn't change anything.</summary>
    public BuyResult CanBuy(string portId, CollectibleItem item, int credits, int freeCargoUnits)
    {
        if (!SellsItem(portId, item))
            return BuyResult.NotSoldHere;
        if (GetRow(portId, item).stock < 1f)
            return BuyResult.OutOfStock;
        if (item.cargoUnitsRequired > freeCargoUnits)
            return BuyResult.NoRoom;
        if (credits < PortSellPrice(portId, item))
            return BuyResult.NotEnoughCredits;
        return BuyResult.Bought;
    }

    /// <summary>
    /// The port sells one unit: takes it from stock, writes a Bought ledger row and returns a new
    /// instance stamped with this port and price (for the buyback rule). Call CanBuy first; the
    /// caller charges the credits and puts the instance aboard.
    /// </summary>
    public ItemInstance RecordPurchase(string portId, CollectibleItem item, string toShipId, string systemId, double simTime, out int price, string npcId = "")
    {
        price = PortSellPrice(portId, item);
        ChangeStockByTrade(portId, item, -1f);

        ItemInstance bought = ItemInstance.Create(item, AcquisitionSource.Bought, systemId, simTime);
        bought.purchasedPortId = portId;
        bought.purchasePrice = price;
        Ledger(LedgerEvent.Bought, bought, "", toShipId, portId, price, npcId);
        return bought;
    }

    private void Ledger(LedgerEvent eventType, ItemInstance instance, string fromShipId, string toShipId, string portId, int price, string npcId = "")
    {
        UniverseState u = universe();
        LedgerRow row = u.ledger.Record(eventType, instance != null ? instance.instanceId : "", instance != null ? instance.itemId : "",
            u.clock.Now, fromShipId, toShipId, portId, price);
        row.npcId = npcId ?? "";
    }

    // ---------------------------------------------------------------- Trades with a ship

    /// <summary>Takes the instance off the ship, sells it to the port and pays the ship. False if it isn't aboard.</summary>
    public bool Sell(Ship ship, string instanceId, string portId, out int price)
    {
        price = 0;
        if (ship == null || DeliveryService.IsPassenger(ship.State.FindCargo(instanceId)))
            return false; // passengers are delivered, never sold
        ItemInstance sold = ship.RemoveCargo(instanceId);
        if (sold == null)
            return false;
        price = RecordSale(portId, sold, ship.Id);
        ship.AddCredits(price);
        return true;
    }

    /// <summary>Buys one unit for the ship: checks stock, room and credits, charges, and puts it aboard.</summary>
    public BuyResult Buy(Ship ship, string portId, CollectibleItem item, string systemId, out ItemInstance bought)
    {
        bought = null;
        if (ship == null)
            return BuyResult.NoShip;

        BuyResult check = CanBuy(portId, item, ship.Credits, ship.CargoUnitsMax - ship.CargoUnitsUsed);
        if (check != BuyResult.Bought)
            return check;

        UniverseState u = universe();
        ItemInstance instance = RecordPurchase(portId, item, ship.Id, systemId, u.clock.Now, out int price);
        if (!ship.TrySpendCredits(price))
            return UndoPurchase(portId, item, instance, BuyResult.NotEnoughCredits);
        if (!ship.AddCargo(instance))
        {
            ship.AddCredits(price);
            return UndoPurchase(portId, item, instance, BuyResult.NoRoom);
        }
        bought = instance;
        return BuyResult.Bought;
    }

    /// <summary>Puts the unit back in stock and drops the ledger row (the checks above make this rare).</summary>
    private BuyResult UndoPurchase(string portId, CollectibleItem item, ItemInstance instance, BuyResult reason)
    {
        ChangeStockByTrade(portId, item, +1f);
        List<LedgerRow> rows = universe().ledger.rows;
        if (rows.Count > 0 && rows[rows.Count - 1].instanceId == instance.instanceId)
            rows.RemoveAt(rows.Count - 1);
        return reason;
    }
}
