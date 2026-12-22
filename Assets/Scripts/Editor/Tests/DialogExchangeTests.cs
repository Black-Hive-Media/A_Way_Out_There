using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for two-way exchanges (step 13b): which replies Port Control offers, and the sheet.</summary>
public class DialogExchangeTests
{
    private const SpacePortDefinition.PortServices SellOnly = SpacePortDefinition.PortServices.Sell;
    private const SpacePortDefinition.PortServices Everything = SpacePortDefinition.PortServices.Sell
        | SpacePortDefinition.PortServices.Buy | SpacePortDefinition.PortServices.Upgrade
        | SpacePortDefinition.PortServices.Repair | SpacePortDefinition.PortServices.Deliveries;

    private readonly List<Object> created = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null)
                Object.DestroyImmediate(o);
        created.Clear();
    }

    private DialogReplyDefinition Reply(string id, int order, DialogAction action, string exchange = "PortArrival")
    {
        var r = ScriptableObject.CreateInstance<DialogReplyDefinition>();
        var so = new SerializedObject(r);
        so.FindProperty(ContentDefinition.IdFieldName).stringValue = id;
        so.ApplyModifiedPropertiesWithoutUndo();
        r.exchangeKey = exchange;
        r.order = order;
        r.label = id;
        r.action = action;
        created.Add(r);
        return r;
    }

    private List<DialogReplyDefinition> PortReplies() => new List<DialogReplyDefinition>
    {
        Reply("visiting", 90, DialogAction.None),
        Reply("sell", 10, DialogAction.OpenSell),
        Reply("repairs", 40, DialogAction.OpenRepairs),
        Reply("upgrades", 30, DialogAction.OpenUpgrades),
        Reply("deliveries", 50, DialogAction.OpenDeliveries),
        Reply("other_exchange", 1, DialogAction.OpenSell, exchange: "SomethingElse"),
    };

    private static string[] Labels(List<DialogReplyDefinition> replies) => replies.Select(r => r.label).ToArray();

    [Test]
    public void Replies_OnlyThisExchange_InOrder_OnlyPagesThePortHas()
    {
        List<DialogReplyDefinition> all = PortReplies();
        CollectionAssert.AreEqual(new[] { "sell", "upgrades", "repairs", "deliveries", "visiting" },
            Labels(DialogExchange.Replies(all, "PortArrival", a => DialogExchange.PortOffers(a, Everything, false))));
        CollectionAssert.AreEqual(new[] { "sell", "visiting" },
            Labels(DialogExchange.Replies(all, "PortArrival", a => DialogExchange.PortOffers(a, SellOnly, false))));
    }

    [Test]
    public void Replies_WornShip_PutsRepairsFirst()
    {
        CollectionAssert.AreEqual(new[] { "repairs", "sell", "upgrades", "deliveries", "visiting" },
            Labels(DialogExchange.Replies(PortReplies(), "PortArrival",
                a => DialogExchange.PortOffers(a, Everything, false), DialogAction.OpenRepairs)));
    }

    [Test]
    public void Deliveries_OfferedWhenCarryingPassengers_EvenWithoutTheService()
    {
        Assert.IsFalse(DialogExchange.PortOffers(DialogAction.OpenDeliveries, SellOnly, carryingPassengers: false));
        Assert.IsTrue(DialogExchange.PortOffers(DialogAction.OpenDeliveries, SellOnly, carryingPassengers: true));
    }

    [Test]
    public void LooksWorn_BelowHalfOnTheHullOrAnyPart()
    {
        Assert.IsFalse(DialogExchange.LooksWorn(0.8f, new[] { new InstalledUpgrade { condition = 0.6f } }));
        Assert.IsTrue(DialogExchange.LooksWorn(0.4f, null));
        Assert.IsTrue(DialogExchange.LooksWorn(1f, new[] { new InstalledUpgrade { condition = 1f }, new InstalledUpgrade { condition = 0.3f } }));
    }

    [Test]
    public void EveryReplyInTheSheet_AnswersWithATriggerThatHasLines()
    {
        Dictionary<string, int> lines = Columns("dialog_lines.csv", "trigger_key");
        string repliesPath = Path.Combine(ContentEditorUtility.SourceRoot, "dialog_replies.csv");
        List<List<string>> replies = Csv.Parse(File.ReadAllText(repliesPath));
        int answer = replies[0].IndexOf("answer_trigger");
        int exchange = replies[0].IndexOf("exchange_key");
        foreach (List<string> row in replies.Skip(1).Where(r => r.Count > answer))
        {
            Assert.IsTrue(lines.ContainsKey(row[exchange].Trim()), $"{row[0]}: no opening line for exchange {row[exchange]}");
            string trigger = row[answer].Trim();
            Assert.IsTrue(trigger.Length == 0 || lines.ContainsKey(trigger), $"{row[0]}: answer {trigger} has no lines");
        }
    }

    private static Dictionary<string, int> Columns(string file, string column)
    {
        List<List<string>> table = Csv.Parse(File.ReadAllText(Path.Combine(ContentEditorUtility.SourceRoot, file)));
        int index = table[0].IndexOf(column);
        var counts = new Dictionary<string, int>();
        foreach (List<string> row in table.Skip(1).Where(r => r.Count > index))
        {
            string key = row[index].Trim();
            counts[key] = counts.TryGetValue(key, out int n) ? n + 1 : 1;
        }
        return counts;
    }
}
