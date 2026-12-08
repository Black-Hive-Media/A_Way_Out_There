using System;
using UnityEditor;

/// <summary>quick_chat.csv. Columns: id, text, kind (AnySalvage, AnyMining), order.</summary>
public sealed class QuickChatTable : ContentTable<QuickChatDefinition>
{
    public override string FileName => "quick_chat.csv";
    public override string ContentFolder => "QuickChat";
    public override string[] Columns => new[] { "id", "text", "kind", "order" };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Quick Chat", priority = 52)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new QuickChatTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Quick Chat", priority = 71)]
    private static void ExportMenu() => ContentCsvImporter.Export(new QuickChatTable());

    protected override void Apply(QuickChatDefinition q, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("text")) q.text = row.Text("text").Trim();
        if (row.Has("kind"))
        {
            string text = row.Text("kind").Trim();
            if (Enum.TryParse(text, true, out QuickChatDefinition.Kind kind) && Enum.IsDefined(typeof(QuickChatDefinition.Kind), kind))
                q.kind = kind;
            else
                report.Error($"{where}: kind '{text}' isn't one of {string.Join(", ", Enum.GetNames(typeof(QuickChatDefinition.Kind)))}.", q);
        }
        q.order = TableCells.Int(row, "order", q.order, where, report);
    }

    protected override string[] ToRow(QuickChatDefinition q, ContentImportReport report) =>
        new[] { q.Id, q.text, q.kind.ToString(), TableCells.Num(q.order) };
}

/// <summary>
/// npc_replies.csv. Columns: id, personality_key (an archetype's personality_key, or default),
/// kind (AnySalvage, AnyMining, NoTip), lines (| variations; tokens {item}, {port}, {price}).
/// </summary>
public sealed class NpcReplyTable : ContentTable<NpcReplyDefinition>
{
    public override string FileName => "npc_replies.csv";
    public override string ContentFolder => "NpcReplies";
    public override string[] Columns => new[] { "id", "personality_key", "kind", "lines" };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/NPC Replies", priority = 53)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new NpcReplyTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/NPC Replies", priority = 72)]
    private static void ExportMenu() => ContentCsvImporter.Export(new NpcReplyTable());

    protected override void Apply(NpcReplyDefinition r, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("personality_key")) r.personalityKey = row.Text("personality_key").Trim();
        if (row.Has("kind"))
        {
            string text = row.Text("kind").Trim();
            if (Enum.TryParse(text, true, out NpcReplyDefinition.Kind kind) && Enum.IsDefined(typeof(NpcReplyDefinition.Kind), kind))
                r.kind = kind;
            else
                report.Error($"{where}: kind '{text}' isn't one of {string.Join(", ", Enum.GetNames(typeof(NpcReplyDefinition.Kind)))}.", r);
        }
        if (row.Has("lines")) r.lines = row.List("lines");
    }

    protected override string[] ToRow(NpcReplyDefinition r, ContentImportReport report) =>
        new[] { r.Id, r.personalityKey, r.kind.ToString(), JoinList(r.lines, r, "lines", report) };
}
