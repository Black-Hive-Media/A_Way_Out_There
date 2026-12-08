using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for hail replies and market tips.</summary>
public class CommsTests
{
    private readonly List<Object> created = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null)
                Object.DestroyImmediate(o);
        created.Clear();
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

    private RefinableItem Item(string id, int baseValue)
    {
        var item = Make<RefinableItem>(id);
        item.itemName = id;
        item.baseValue = baseValue;
        return item;
    }

    [Test]
    public void Reply_FillsItemPortAndPriceTokens()
    {
        var reply = Make<NpcReplyDefinition>("reply_test");
        reply.lines = new[] { "{port} pays {price} CR for {item}." };
        Assert.AreEqual("The Refinery pays 60 CR for Gold.", reply.Pick(new System.Random(1), "Gold", "The Refinery", 60));
    }

    [Test]
    public void Tips_RankByPriceOverBaseValue_AndSkipPortsThatDontBuy()
    {
        var gold = Item("itm_test_gold", 40);
        var rock = Item("itm_test_rock", 10);
        var refinery = Make<SpacePortDefinition>("port_test_refinery");
        var city = Make<SpacePortDefinition>("port_test_city");

        List<CommsTips.Tip> best = CommsTips.Best(new[]
        {
            new CommsTips.Tip { item = gold, port = refinery, price = 60 }, // 1.5x
            new CommsTips.Tip { item = rock, port = city, price = 25 },     // 2.5x, the better deal
            new CommsTips.Tip { item = gold, port = city, price = 0 },      // doesn't buy it
        }, 3);

        Assert.AreEqual(2, best.Count);
        Assert.AreEqual(rock, best[0].item);
        Assert.AreEqual(gold, best[1].item);
    }
}
