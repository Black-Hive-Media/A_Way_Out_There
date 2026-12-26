using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Edit Mode tests for the Codex screen's pages and hints (CodexBook).</summary>
public class CodexScreenTests
{
    private readonly List<Object> created = new List<Object>();
    private SolarSystemDefinition red, sol;
    private RefinableItem gold, ore;
    private MedicalSupply bandages;
    private SpoiledGoods expired;
    private ItemVariantDefinition glittering, pure;

    [SetUp]
    public void SetUp()
    {
        red = Make<SolarSystemDefinition>("sys_test_red");
        red.displayName = "Red System";
        sol = Make<SolarSystemDefinition>("sys_test_sol");
        sol.displayName = "Sol System";
        gold = Item<RefinableItem>("itm_test_gold", "Gold", 50);
        ore = Item<RefinableItem>("itm_test_ore", "Ore", 10);
        expired = Item<SpoiledGoods>("itm_test_expired", "Expired Medicine", 5);
        bandages = Item<MedicalSupply>("itm_test_bandages", "Bandages", 30);
        bandages.perishSeconds = 60;
        bandages.perishedItem = expired;
        glittering = Variant("var_test_glittering", gold, "Glittering", 5f);
        pure = Variant("var_test_pure", gold, "Pure", 20f);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null)
                Object.DestroyImmediate(o);
        created.Clear();
    }

    [Test]
    public void Pages_GroupByCategory_CheapestFirst_VariantsAfterTheirItem()
    {
        var order = new List<string> { ItemCategories.Medical, ItemCategories.Refinable, ItemCategories.Spoiled };
        var codex = new List<CodexEntry> { new CodexEntry { itemId = gold.Id, variantId = pure.Id } };

        List<CodexSlot> slots = CodexBook.Slots(new CollectibleItem[] { gold, expired, ore, bandages }, new[] { glittering, pure }, order, codex);

        CollectionAssert.AreEqual(new[] { "Bandages", "Ore", "Gold", "Pure Gold", "Glittering Gold", "Expired Medicine" }, slots.Select(s => s.Name).ToArray());
        CollectionAssert.AreEqual(new[] { false, false, false, true, false, false }, slots.Select(s => s.IsFound).ToArray(), "only the page someone found");
    }

    [Test]
    public void Hints_SayWhereToLook()
    {
        var spawns = new List<ItemSpawnDefinition>
        {
            Spawn(gold, red, ItemSpawnDefinition.Source.DebrisField),
            Spawn(gold, sol, ItemSpawnDefinition.Source.DebrisField),
            Spawn(ore, red, ItemSpawnDefinition.Source.AsteroidLarge, laserTier: 2),
        };
        var items = new CollectibleItem[] { gold, ore, bandages, expired };

        Assert.AreEqual("Floats in the Red and Sol systems.", CodexBook.Hint(Slot(gold), spawns, items));
        Assert.AreEqual("Mined from asteroids in the Red system with a stronger laser.", CodexBook.Hint(Slot(ore), spawns, items));
        Assert.AreEqual("It's what's left of Bandages after too long aboard.", CodexBook.Hint(Slot(expired), spawns, items));
        Assert.AreEqual("About 1 in 20 Gold finds is this kind. Floats in the Red and Sol systems.",
            CodexBook.Hint(new CodexSlot { item = gold, variant = glittering }, spawns, items));
        Assert.AreEqual("Keep exploring!", CodexBook.Hint(Slot(bandages), spawns, items));
    }

    [Test]
    public void When_CountsTimeIntoTheUniverse()
    {
        Assert.AreEqual("in this universe's first minute", CodexBook.When(42));
        Assert.AreEqual("12 m into this universe", CodexBook.When(12 * 60 + 5));
        Assert.AreEqual("1 h 12 m into this universe", CodexBook.When(72 * 60));
    }

    private static CodexSlot Slot(CollectibleItem item) => new CodexSlot { item = item };

    private T Item<T>(string id, string name, int baseValue) where T : CollectibleItem
    {
        T item = Make<T>(id);
        item.itemName = name;
        item.baseValue = baseValue;
        return item;
    }

    private ItemVariantDefinition Variant(string id, CollectibleItem item, string name, float percent)
    {
        var v = Make<ItemVariantDefinition>(id);
        v.item = item;
        v.displayName = name;
        v.spawnPercent = percent;
        return v;
    }

    private ItemSpawnDefinition Spawn(CollectibleItem item, SolarSystemDefinition system, ItemSpawnDefinition.Source source, int laserTier = 1)
    {
        var s = Make<ItemSpawnDefinition>($"spn_test_{item.Id}_{system.Id}_{source}");
        s.item = item;
        s.system = system;
        s.source = source;
        s.minLaserTier = laserTier;
        return s;
    }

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
}
