using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for port markets (Window > General > Test Runner > EditMode).</summary>
public class MarketTests
{
    private readonly List<Object> created = new List<Object>();
    private EconomySettings settings;
    private UniverseState universe;

    [SetUp]
    public void SetUp()
    {
        settings = EconomySettings.CreateDefaults();
        created.Add(settings);
        universe = new UniverseState();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null)
                Object.DestroyImmediate(o);
        created.Clear();
    }

    // ---------------------------------------------------------------- helpers

    private T Make<T>(string id) where T : ContentDefinition
    {
        var asset = ScriptableObject.CreateInstance<T>();
        asset.name = id;
        var so = new SerializedObject(asset);
        so.FindProperty(ContentDefinition.IdFieldName).stringValue = id;
        so.ApplyModifiedPropertiesWithoutUndo();
        created.Add(asset);
        return asset;
    }

    private T Item<T>(string id, int baseValue) where T : CollectibleItem
    {
        T item = Make<T>(id);
        item.itemName = id;
        item.baseValue = baseValue;
        item.cargoUnitsRequired = 1;
        return item;
    }

    private PortDemandDefinition Demand(string id, SpacePortDefinition port, CollectibleItem item, string category, float mult, int target)
    {
        var d = Make<PortDemandDefinition>(id);
        d.port = port;
        d.item = item;
        d.categoryId = category ?? "";
        d.priceMultiplier = mult;
        d.targetStock = target;
        return d;
    }

    private MarketService Service(params ContentDefinition[] content)
    {
        var db = ScriptableObject.CreateInstance<ContentDatabase>();
        db.EditorSetEntries(new List<ContentDefinition>(content));
        created.Add(db);
        return new MarketService(() => universe, db, settings);
    }

    private static ItemInstance Instance(CollectibleItem item, string instanceId) =>
        new ItemInstance { instanceId = instanceId, itemId = item.Id, source = AcquisitionSource.Mined, acquiredSystemId = "sys_sol" };

    // ---------------------------------------------------------------- formula

    [Test]
    public void Mid_FollowsTheCurve_AndClamps()
    {
        // At target stock the price is base × multipliers.
        Assert.AreEqual(100f, MarketMath.Mid(100, 1, 1, 20, 20, 0.6f, 40, 300), 0.01f);
        Assert.AreEqual(125f, MarketMath.Mid(100, 1, 1.25f, 20, 20, 0.6f, 40, 300), 0.01f);
        // Design doc: half the target ≈ 1.5×, double ≈ 0.66×.
        Assert.AreEqual(151.6f, MarketMath.Mid(100, 1, 1, 10, 20, 0.6f, 40, 300), 0.1f);
        Assert.AreEqual(66.0f, MarketMath.Mid(100, 1, 1, 40, 20, 0.6f, 40, 300), 0.1f);
        // Empty port: ceiling, not infinity. Flooded port: floor.
        Assert.AreEqual(300f, MarketMath.Mid(100, 1, 1, 0, 20, 0.6f, 40, 300));
        Assert.AreEqual(40f, MarketMath.Mid(100, 1, 1, 100000, 20, 0.6f, 40, 300));
    }

    [Test]
    public void Spread_SellsAboveBuys_AndBuyNeverDropsBelowTheFloor()
    {
        Assert.AreEqual(90, MarketMath.PortBuyPrice(100, 0.1f, 40));
        Assert.AreEqual(110, MarketMath.PortSellPrice(100, 0.1f, 40));
        Assert.AreEqual(40, MarketMath.PortBuyPrice(40, 0.1f, 40), "floor holds after the spread");
        Assert.Greater(MarketMath.PortSellPrice(40, 0.1f, 40), MarketMath.PortBuyPrice(40, 0.1f, 40));

        var gold = Item<RefinableItem>("itm_test_gold", 40);
        Assert.AreEqual(16, MarketMath.MinPrice(gold, settings), "40% of base value");
        Assert.AreEqual(120, MarketMath.MaxPrice(gold, settings), "300% of base value");
        gold.minPrice = 25;
        gold.maxPrice = 60;
        Assert.AreEqual(25, MarketMath.MinPrice(gold, settings), "an item's own floor wins");
        Assert.AreEqual(60, MarketMath.MaxPrice(gold, settings));
    }

    [Test]
    public void Buyback_PaysTheLowerOfMarketAndPurchaseMinusDiscount()
    {
        Assert.AreEqual(85, MarketMath.BuybackPrice(120, 100, 0.15f), "market pays more: capped at 85% of purchase");
        Assert.AreEqual(70, MarketMath.BuybackPrice(70, 100, 0.15f), "market pays less: market price");

        var port = Make<SpacePortDefinition>("port_test");
        var gold = Item<RefinableItem>("itm_test_gold", 100);
        MarketService markets = Service(port, gold, Demand("dem_test", port, gold, null, 1, 20));

        ItemInstance bought = Instance(gold, "bought01");
        bought.purchasedPortId = "port_test";
        bought.purchasePrice = 110;
        ItemInstance elsewhere = Instance(gold, "bought02");
        elsewhere.purchasedPortId = "port_other";
        elsewhere.purchasePrice = 50;

        Assert.AreEqual(90, markets.PortBuyPrice("port_test", gold));
        Assert.IsTrue(MarketService.IsBuyback("port_test", bought));
        Assert.AreEqual(90, markets.QuoteSale("port_test", bought), "floor(110 × 0.85) = 93, market 90: market wins");
        bought.purchasePrice = 100;
        Assert.AreEqual(85, markets.QuoteSale("port_test", bought));
        Assert.IsFalse(MarketService.IsBuyback("port_test", elsewhere));
        Assert.AreEqual(90, markets.QuoteSale("port_test", elsewhere), "bought at another port: normal price");
    }

    // ---------------------------------------------------------------- service

    [Test]
    public void Selling_RecalculatesAfterEveryUnit_AndStopsGrowingAtMaxStock()
    {
        var port = Make<SpacePortDefinition>("port_test");
        var gold = Item<RefinableItem>("itm_test_gold", 40);
        PortDemandDefinition demand = Demand("dem_test", port, gold, null, 1.25f, 10);
        demand.maxStock = 15;
        MarketService markets = Service(port, gold, demand);

        var prices = new List<int>();
        for (int i = 0; i < 20; i++)
            prices.Add(markets.RecordSale("port_test", Instance(gold, "sale" + i), "ship_1"));

        Assert.AreEqual(45, prices[0], "40 × 1.25 = 50 mid, less 10% spread");
        for (int i = 1; i < prices.Count; i++)
            Assert.LessOrEqual(prices[i], prices[i - 1], $"unit {i} pays no more than the one before");
        Assert.Less(prices[5], prices[0]);
        Assert.GreaterOrEqual(prices[19], MarketMath.MinPrice(gold, settings), "always at least the floor");

        PortMarketRow row = markets.PeekRow("port_test", "itm_test_gold");
        Assert.AreEqual(15f, row.stock, "stock stops at max_stock");
        Assert.AreEqual(prices[19], prices[18], "past max stock the price stops falling");
        Assert.AreEqual(20, universe.ledger.rows.Count);
        Assert.AreEqual(LedgerEvent.Sold, universe.ledger.rows[0].eventType);
        Assert.AreEqual(45, universe.ledger.rows[0].price);
        Assert.AreEqual("port_test", universe.ledger.rows[0].portId);
    }

    [Test]
    public void Buying_TakesStock_StampsThePurchase_AndChecksEverything()
    {
        var port = Make<SpacePortDefinition>("port_test");
        var bandages = Item<MedicalSupply>("itm_test_bandages", 80);
        var gold = Item<RefinableItem>("itm_test_gold", 40);
        MarketService markets = Service(port, bandages, gold, Demand("dem_test", port, bandages, null, 1, 2));

        int price = markets.PortSellPrice("port_test", bandages);
        Assert.AreEqual(88, price, "80 at target, plus 10% spread");
        Assert.AreEqual(BuyResult.NotSoldHere, markets.CanBuy("port_test", gold, 1000, 10));
        Assert.AreEqual(BuyResult.NotEnoughCredits, markets.CanBuy("port_test", bandages, price - 1, 10));
        Assert.AreEqual(BuyResult.NoRoom, markets.CanBuy("port_test", bandages, 1000, 0));
        Assert.AreEqual(BuyResult.Bought, markets.CanBuy("port_test", bandages, price, 1));

        ItemInstance first = markets.RecordPurchase("port_test", bandages, "ship_1", "sys_sol", 5, out int paid);
        Assert.AreEqual(price, paid);
        Assert.AreEqual(AcquisitionSource.Bought, first.source);
        Assert.AreEqual("port_test", first.purchasedPortId);
        Assert.AreEqual(price, first.purchasePrice);
        Assert.AreEqual("itm_test_bandages", first.itemId);
        Assert.AreEqual(1f, markets.PeekRow("port_test", "itm_test_bandages").stock);
        Assert.Greater(markets.PortSellPrice("port_test", bandages), price, "less stock: dearer");

        markets.RecordPurchase("port_test", bandages, "ship_1", "sys_sol", 6, out _);
        Assert.AreEqual(BuyResult.OutOfStock, markets.CanBuy("port_test", bandages, 1000, 10));

        LedgerRow row = universe.ledger.rows[0];
        Assert.AreEqual(LedgerEvent.Bought, row.eventType);
        Assert.AreEqual("ship_1", row.toShipId);
        Assert.AreEqual(price, row.price);

        Assert.Less(markets.QuoteSale("port_test", first), price, "no instant buy-and-resell profit");
    }

    [Test]
    public void Demand_ItemRowBeatsCategoryRow_AndUnlistedItemsUseDefaults()
    {
        var port = Make<SpacePortDefinition>("port_test");
        var bandages = Item<MedicalSupply>("itm_test_bandages", 80);
        var kit = Item<MedicalSupply>("itm_test_kit", 100);
        var gold = Item<RefinableItem>("itm_test_gold", 40);
        PortDemandDefinition category = Demand("dem_cat", port, null, ItemCategories.Medical, 1.5f, 10);
        PortDemandDefinition itemRow = Demand("dem_item", port, kit, null, 0.5f, 10);
        MarketService markets = Service(port, bandages, kit, gold, category, itemRow);

        Assert.AreSame(category, markets.FindDemand("port_test", bandages));
        Assert.AreSame(itemRow, markets.FindDemand("port_test", kit));
        Assert.IsNull(markets.FindDemand("port_test", gold));
        Assert.IsNull(markets.FindDemand("port_elsewhere", bandages));

        Assert.AreEqual(36, markets.PortBuyPrice("port_test", gold), "no demand row: ×1 at the default target, less spread");
        Assert.AreEqual(settings.defaultTargetStock, markets.GetRow("port_test", gold).stock);

        List<MarketListing> listings = markets.Listings("port_test");
        CollectionAssert.AreEquivalent(new[] { "itm_test_bandages", "itm_test_kit" }, listings.ConvertAll(l => l.item.Id),
            "the port sells only what it has a demand row for");
        Assert.LessOrEqual(listings[0].price, listings[1].price, "cheapest first");
    }

    [Test]
    public void Markets_AreSaved_AndBoughtItemsKeepTheirPurchase()
    {
        universe.markets.Add(new PortMarketRow { portId = "port_refinery", itemId = "itm_gold", stock = 31.5f, lastPrice = 44 });
        var item = new ItemInstance { instanceId = "abc", itemId = "itm_bandages", source = AcquisitionSource.Bought, purchasedPortId = "port_refinery", purchasePrice = 88 };
        var ship = new ShipSave { state = new ShipState { id = "ship_1" } };
        ship.state.cargo.Add(item);

        SaveData back = SaveJson.Deserialize(SaveJson.Serialize(new SaveData { universe = universe, ships = { ship } }));

        Assert.AreEqual(1, back.universe.markets.Count);
        Assert.AreEqual("itm_gold", back.universe.markets[0].itemId);
        Assert.AreEqual(31.5f, back.universe.markets[0].stock);
        Assert.AreEqual(44, back.universe.markets[0].lastPrice);
        ItemInstance loaded = back.ships[0].state.cargo[0];
        Assert.AreEqual(AcquisitionSource.Bought, loaded.source);
        Assert.AreEqual("port_refinery", loaded.purchasedPortId);
        Assert.AreEqual(88, loaded.purchasePrice);

        // A step 5 save has no markets list: it loads with an empty one.
        SaveData old = SaveJson.Deserialize("{\"schemaVersion\":1,\"universe\":{\"clock\":{\"seconds\":3}},\"ships\":[]}");
        Assert.IsNotNull(old.universe.markets);
        Assert.IsEmpty(old.universe.markets);
    }

    [Test]
    public void Ledger_RollUp_CountsPurchases()
    {
        var ledger = new ItemLedger();
        ledger.Record(LedgerEvent.Bought, "x", "itm_bandages", 1, toShipId: "ship_1", portId: "port_refinery", price: 88);
        ledger.Record(LedgerEvent.Sold, "x", "itm_bandages", 2, fromShipId: "ship_1", portId: "port_city", price: 95);
        var totals = new List<ItemHistoryTotals>();
        Assert.AreEqual(2, ledger.RollUp(new HashSet<string>(), totals));
        Assert.AreEqual(1, totals[0].countBought);
        Assert.AreEqual(88, totals[0].totalSpent);
        Assert.AreEqual(95, totals[0].totalEarned);
    }
}
