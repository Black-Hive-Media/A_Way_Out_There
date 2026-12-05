using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for item spawns, variants, the Codex and the real item content.</summary>
public class ItemContentTests
{
    private readonly List<Object> created = new List<Object>();
    private SolarSystemDefinition sol;
    private SolarSystemDefinition away;
    private RefinableItem gold;
    private RefinableItem tritanium;

    [SetUp]
    public void SetUp()
    {
        sol = Make<SolarSystemDefinition>("sys_test_sol");
        away = Make<SolarSystemDefinition>("sys_test_away");
        gold = Item<RefinableItem>("itm_test_gold", 40);
        tritanium = Item<RefinableItem>("itm_test_tritanium", 20);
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
        item.itemName = id.Replace("itm_test_", "");
        item.baseValue = baseValue;
        item.cargoUnitsRequired = 1;
        return item;
    }

    private ItemSpawnDefinition Spawn(string id, SolarSystemDefinition system, CollectibleItem item, ItemSpawnDefinition.Source source, int weight, int minTier = 1)
    {
        var s = Make<ItemSpawnDefinition>(id);
        s.system = system;
        s.item = item;
        s.source = source;
        s.weight = weight;
        s.minLaserTier = minTier;
        return s;
    }

    private ItemVariantDefinition Variant(string id, CollectibleItem item, string name, float multiplier, float percent)
    {
        var v = Make<ItemVariantDefinition>(id);
        v.item = item;
        v.displayName = name;
        v.valueMultiplier = multiplier;
        v.spawnPercent = percent;
        return v;
    }

    private ContentDatabase Database(params ContentDefinition[] content)
    {
        var db = ScriptableObject.CreateInstance<ContentDatabase>();
        db.EditorSetEntries(new List<ContentDefinition>(content));
        created.Add(db);
        return db;
    }

    // ---------------------------------------------------------------- spawns

    [Test]
    public void PickSpawn_OnlyUsesRulesForThisSystemAndSource()
    {
        var catalog = new ItemCatalog(Database(sol, away, gold, tritanium,
            Spawn("spn_a", sol, gold, ItemSpawnDefinition.Source.DebrisField, 10),
            Spawn("spn_b", away, tritanium, ItemSpawnDefinition.Source.DebrisField, 10),
            Spawn("spn_c", sol, tritanium, ItemSpawnDefinition.Source.AsteroidLarge, 10)), seed: 7);

        for (int i = 0; i < 50; i++)
            Assert.AreEqual(gold, catalog.PickSpawn(sol.Id, ItemSpawnDefinition.Source.DebrisField, 1));
        Assert.IsNull(catalog.PickSpawn(sol.Id, ItemSpawnDefinition.Source.AsteroidTiny, 1), "no rule for tiny rocks");
    }

    [Test]
    public void PickSpawn_RareDropNeedsTheLaserTier()
    {
        var catalog = new ItemCatalog(Database(sol, gold, tritanium,
            Spawn("spn_common", sol, gold, ItemSpawnDefinition.Source.AsteroidLarge, 10),
            Spawn("spn_rare", sol, tritanium, ItemSpawnDefinition.Source.AsteroidLarge, 1000, minTier: 3)), seed: 7);

        for (int i = 0; i < 50; i++)
            Assert.AreEqual(gold, catalog.PickSpawn(sol.Id, ItemSpawnDefinition.Source.AsteroidLarge, 2));

        int rare = 0;
        for (int i = 0; i < 200; i++)
            if (catalog.PickSpawn(sol.Id, ItemSpawnDefinition.Source.AsteroidLarge, 3) == tritanium)
                rare++;
        Assert.Greater(rare, 150, "with tier 3 the heavy rare rule dominates");
    }

    // ---------------------------------------------------------------- variants

    [Test]
    public void PickVariant_SpawnPercentIsTheShareOfFinds()
    {
        ItemVariantDefinition glittering = Variant("var_test_glittering", gold, "Glittering", 1.5f, 10f);
        var catalog = new ItemCatalog(Database(gold, tritanium, glittering), seed: 12345);

        int hits = 0;
        const int rolls = 5000;
        for (int i = 0; i < rolls; i++)
            if (catalog.PickVariant(gold) == glittering)
                hits++;
        Assert.That(hits / (float)rolls, Is.InRange(0.08f, 0.12f));
        Assert.IsNull(catalog.PickVariant(tritanium), "items with no variants are always plain");
    }

    [Test]
    public void Variant_ChangesNameAndSalePrice_ButNotForPlainItems()
    {
        ItemVariantDefinition glittering = Variant("var_test_glittering", gold, "Glittering", 1.5f, 10f);
        var port = Make<SpacePortDefinition>("port_test");
        var demand = Make<PortDemandDefinition>("dem_test_gold");
        demand.port = port;
        demand.item = gold;
        demand.priceMultiplier = 1f;
        demand.targetStock = 20;
        ContentDatabase db = Database(gold, glittering, port, demand);
        var catalog = new ItemCatalog(db);
        var settings = EconomySettings.CreateDefaults();
        created.Add(settings);
        var markets = new MarketService(() => new UniverseState(), db, settings) { VariantMultiplier = catalog.ValueMultiplier };

        ItemInstance plain = ItemInstance.Create(gold, AcquisitionSource.Mined, "sys_test", 0);
        ItemInstance shiny = ItemInstance.Create(gold, AcquisitionSource.Mined, "sys_test", 0, glittering);

        Assert.AreEqual("gold", catalog.NameOf(plain));
        Assert.AreEqual("Glittering gold", catalog.NameOf(shiny));
        int plainPrice = markets.QuoteSale(port.Id, plain);
        Assert.AreEqual(Mathf.RoundToInt(plainPrice * 1.5f), markets.QuoteSale(port.Id, shiny));
    }

    // ---------------------------------------------------------------- codex

    [Test]
    public void Codex_RecordsOnlyTheFirstFindOfEachItemAndVariant()
    {
        ItemVariantDefinition glittering = Variant("var_test_glittering", gold, "Glittering", 1.5f, 10f);
        var codex = new List<CodexEntry>();

        Assert.IsNotNull(Codex.NoteFind(codex, ItemInstance.Create(gold, AcquisitionSource.Mined, "sys_a", 5), "ship_1", 5));
        Assert.IsNull(Codex.NoteFind(codex, ItemInstance.Create(gold, AcquisitionSource.Debris, "sys_a", 9), "ship_2", 9), "plain gold already found");
        Assert.IsNotNull(Codex.NoteFind(codex, ItemInstance.Create(gold, AcquisitionSource.Mined, "sys_a", 12, glittering), "ship_2", 12), "glittering gold is a new find");

        Assert.AreEqual(2, codex.Count);
        Assert.AreEqual("ship_1", Codex.Find(codex, gold.Id, "").firstFoundByShipId);
        Assert.AreEqual("ship_2", Codex.Find(codex, gold.Id, glittering.Id).firstFoundByShipId);
    }

    // ---------------------------------------------------------------- the real content

    [Test]
    public void RealContent_ItemCategoriesVariantsAndSpawnsAreComplete()
    {
        var db = AssetDatabase.LoadAssetAtPath<ContentDatabase>(ContentEditorUtility.DatabasePath);
        Assert.IsNotNull(db, "no ContentDatabase at " + ContentEditorUtility.DatabasePath);

        var problems = new List<string>();
        foreach (CollectibleItem item in db.All<CollectibleItem>())
            if (!string.IsNullOrEmpty(item.CategoryId) && !db.TryGet(item.CategoryId, out ItemCategoryDefinition _))
                problems.Add($"{item.Id}: category '{item.CategoryId}' has no row in item_categories.csv");
        foreach (ItemVariantDefinition v in db.All<ItemVariantDefinition>())
            if (v.item == null)
                problems.Add($"{v.Id}: no item");
        foreach (ItemSpawnDefinition s in db.All<ItemSpawnDefinition>())
            if (s.item == null || s.system == null)
                problems.Add($"{s.Id}: missing item or system");
        if (db.All<ItemSpawnDefinition>().Count == 0)
            problems.Add("no item spawns at all, so nothing would appear in space");

        Assert.IsEmpty(problems, string.Join("\n", problems));
    }
}
