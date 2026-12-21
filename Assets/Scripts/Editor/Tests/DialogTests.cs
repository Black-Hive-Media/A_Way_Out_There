using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Edit Mode tests for the dialog system (step 13a): picking lines, tone, cooldowns and the sheet.</summary>
public class DialogTests
{
    private readonly List<Object> created = new List<Object>();
    private readonly List<DialogLineDefinition> lines = new List<DialogLineDefinition>();
    private double clock;

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            if (o != null)
                Object.DestroyImmediate(o);
        created.Clear();
        lines.Clear();
        clock = 0;
    }

    private DialogLineDefinition Row(string id, string trigger, SpeakerKind speaker, string text,
        string key = "", DialogTone tone = DialogTone.Any, float cooldown = 0f, string portId = "")
    {
        var row = ScriptableObject.CreateInstance<DialogLineDefinition>();
        var so = new SerializedObject(row);
        so.FindProperty(ContentDefinition.IdFieldName).stringValue = id;
        so.ApplyModifiedPropertiesWithoutUndo();
        row.triggerKey = trigger;
        row.speakerKind = speaker;
        row.speakerKey = key;
        row.tone = tone;
        row.lines = new[] { text };
        row.cooldownSeconds = cooldown;
        row.portId = portId;
        created.Add(row);
        lines.Add(row);
        return row;
    }

    private DialogService Service(int seed = 1) => new DialogService(() => lines, () => clock, new System.Random(seed));

    private static DialogAsk Ask(SpeakerKind speaker, string key = "", ShipAiTone tone = ShipAiTone.Mixed,
        string listener = "ship_1", string portId = "") =>
        new DialogAsk { speaker = speaker, speakerKey = key, tone = tone, listenerId = listener, portId = portId };

    [Test]
    public void Fill_ReplacesTokens_FirstValueWins()
    {
        Assert.AreEqual("Gold at Refinery for 60 CR, Ship 1.",
            DialogService.Fill("{item} at {port} for {price} CR, {ship}.", ("item", "Gold"), ("port", "Refinery"),
                ("price", "60"), ("ship", "Ship 1"), ("ship", "Ignored")));
        Assert.AreEqual("Hi {nobody}", DialogService.Fill("Hi {nobody}"));
    }

    [Test]
    public void Speaker_OwnLinesWin_ElseDefaults()
    {
        Row("dlg_t_default", "Bye", SpeakerKind.Trader, "Bye!");
        Row("dlg_t_hauler", "Bye", SpeakerKind.Trader, "Hmph. Bye.", key: "hauler_gruff");
        DialogService dialog = Service();

        Assert.AreEqual("Hmph. Bye.", dialog.Line("Bye", Ask(SpeakerKind.Trader, "hauler_gruff")).text);
        Assert.AreEqual("Bye!", dialog.Line("Bye", Ask(SpeakerKind.Trader, "medic_cheerful")).text);
        Assert.IsTrue(dialog.Line("Bye", Ask(SpeakerKind.PortControl)).IsEmpty, "another speaker kind's lines");
        Assert.IsTrue(dialog.Line("Hello", Ask(SpeakerKind.Trader)).IsEmpty, "no lines for this trigger");
    }

    [Test]
    public void ShipAiTone_PicksMatchingRows_AnyRowsSuitEveryTone()
    {
        Row("dlg_t_helpful", "CargoBayFull", SpeakerKind.ShipAI, "Cargo bay is full!", tone: DialogTone.Helpful);
        Row("dlg_t_cheeky", "CargoBayFull", SpeakerKind.ShipAI, "We are stuffed!", tone: DialogTone.Cheeky);
        Row("dlg_t_any", "Hello", SpeakerKind.ShipAI, "Hello!");
        DialogService dialog = Service();

        for (int i = 0; i < 30; i++)
        {
            Assert.AreEqual("Cargo bay is full!", dialog.Line("CargoBayFull", Ask(SpeakerKind.ShipAI, tone: ShipAiTone.Helpful)).text);
            Assert.AreEqual("We are stuffed!", dialog.Line("CargoBayFull", Ask(SpeakerKind.ShipAI, tone: ShipAiTone.Cheeky)).text);
            Assert.AreEqual("Hello!", dialog.Line("Hello", Ask(SpeakerKind.ShipAI, tone: ShipAiTone.Cheeky)).text);
        }

        var mixed = new HashSet<string>();
        for (int i = 0; i < 200; i++)
            mixed.Add(dialog.Line("CargoBayFull", Ask(SpeakerKind.ShipAI, tone: ShipAiTone.Mixed)).text);
        Assert.AreEqual(2, mixed.Count, "Mixed says both, now and then");
    }

    [Test]
    public void ShipAiTone_FallsBackWhenOnlyTheOtherToneHasLines()
    {
        Row("dlg_t_cheeky_only", "AsteroidDestroyed", SpeakerKind.ShipAI, "Welp!", tone: DialogTone.Cheeky);
        Assert.AreEqual("Welp!", Service().Line("AsteroidDestroyed", Ask(SpeakerKind.ShipAI, tone: ShipAiTone.Helpful)).text);
    }

    [Test]
    public void PortCondition_OnlyAtThatPort()
    {
        Row("dlg_t_city", "PortWelcome", SpeakerKind.PortControl, "Welcome to the city!", portId: "port_city");
        DialogService dialog = Service();
        Assert.AreEqual("Welcome to the city!", dialog.Line("PortWelcome", Ask(SpeakerKind.PortControl, portId: "port_city")).text);
        Assert.IsTrue(dialog.Line("PortWelcome", Ask(SpeakerKind.PortControl, portId: "port_refinery")).IsEmpty);
    }

    [Test]
    public void Cooldown_WaitsPerCrew()
    {
        Row("dlg_t_idle", "IdleConversation", SpeakerKind.ShipAI, "Hmm.", cooldown: 30f);
        DialogService dialog = Service();

        Assert.IsFalse(dialog.Line("IdleConversation", Ask(SpeakerKind.ShipAI, listener: "ship_1")).IsEmpty);
        clock = 10;
        Assert.IsTrue(dialog.Line("IdleConversation", Ask(SpeakerKind.ShipAI, listener: "ship_1")).IsEmpty, "still cooling down");
        Assert.IsFalse(dialog.Line("IdleConversation", Ask(SpeakerKind.ShipAI, listener: "ship_2")).IsEmpty, "another crew");
        clock = 31;
        Assert.IsFalse(dialog.Line("IdleConversation", Ask(SpeakerKind.ShipAI, listener: "ship_1")).IsEmpty, "cooled down");
    }

    [Test]
    public void Line_CarriesTheRowsChannel()
    {
        DialogLineDefinition row = Row("dlg_t_port", "PortFarewell", SpeakerKind.PortControl, "Fly safe!");
        row.channel = DialogChannel.PortComms;
        Assert.AreEqual(DialogChannel.PortComms, Service().Line("PortFarewell", Ask(SpeakerKind.PortControl)).channel);
    }

    // ---------------------------------------------------------------- The sheet

    private static List<Dictionary<string, string>> Sheet()
    {
        string path = Path.Combine(ContentEditorUtility.SourceRoot, "dialog_lines.csv");
        Assert.IsTrue(File.Exists(path), path);
        List<List<string>> table = Csv.Parse(File.ReadAllText(path));
        List<string> header = table[0];
        var rows = new List<Dictionary<string, string>>();
        foreach (List<string> cells in table.Skip(1).Where(c => c.Any(x => !string.IsNullOrWhiteSpace(x))))
        {
            var row = new Dictionary<string, string>();
            for (int i = 0; i < header.Count; i++)
                row[header[i]] = i < cells.Count ? cells[i].Trim() : "";
            rows.Add(row);
        }
        return rows;
    }

    [Test]
    public void EveryTriggerTheCodeUses_HasALine()
    {
        var triggers = new HashSet<string>(Sheet().Select(r => r["trigger_key"]));
        var missing = typeof(DialogTriggers).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue())
            .Where(t => !triggers.Contains(t))
            .ToList();
        CollectionAssert.IsEmpty(missing, "Triggers in DialogTriggers with no row in dialog_lines.csv");
    }

    [Test]
    public void EveryTraderAndPortTrigger_HasDefaultLines()
    {
        List<Dictionary<string, string>> rows = Sheet();
        foreach (string speaker in new[] { "Trader", "PortControl" })
        {
            var triggers = rows.Where(r => r["speaker_kind"] == speaker).Select(r => r["trigger_key"]).Distinct();
            foreach (string trigger in triggers)
                Assert.IsTrue(rows.Any(r => r["speaker_kind"] == speaker && r["trigger_key"] == trigger && r["speaker_key"].Length == 0),
                    $"{speaker} {trigger} needs a row with a blank speaker_key for personalities without their own");
        }
    }
}
