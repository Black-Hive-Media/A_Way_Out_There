using System;
using UnityEditor;

/// <summary>
/// dialog_lines.csv (step 13a). Columns: id, trigger_key, speaker_kind, speaker_key, channel, tone,
/// lines (| variations; {tokens}), weight, cooldown_seconds, system_id, port_id.
/// </summary>
public sealed class DialogLineTable : ContentTable<DialogLineDefinition>
{
    public override string FileName => "dialog_lines.csv";
    public override string ContentFolder => "DialogLines";
    public override string[] Columns => new[]
    {
        "id", "trigger_key", "speaker_kind", "speaker_key", "channel", "tone", "lines",
        "weight", "cooldown_seconds", "system_id", "port_id",
    };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Dialog Lines", priority = 56)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new DialogLineTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Dialog Lines", priority = 75)]
    private static void ExportMenu() => ContentCsvImporter.Export(new DialogLineTable());

    protected override void Apply(DialogLineDefinition d, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("trigger_key")) d.triggerKey = row.Text("trigger_key").Trim();
        d.speakerKind = EnumCell(row, "speaker_kind", d.speakerKind, where, report, d);
        if (row.Has("speaker_key")) d.speakerKey = row.Text("speaker_key").Trim();
        d.channel = EnumCell(row, "channel", d.channel, where, report, d);
        d.tone = EnumCell(row, "tone", d.tone, where, report, d);
        if (row.Has("lines")) d.lines = row.List("lines");
        d.weight = TableCells.Float(row, "weight", d.weight, where, report, FileName);
        d.cooldownSeconds = TableCells.Float(row, "cooldown_seconds", d.cooldownSeconds, where, report, FileName);
        if (row.Has("system_id")) d.systemId = row.Text("system_id").Trim();
        if (row.Has("port_id")) d.portId = row.Text("port_id").Trim();

        if (string.IsNullOrEmpty(d.triggerKey))
            report.Error($"{where}: trigger_key is empty.", d);
        if (d.lines == null || d.lines.Length == 0)
            report.Warn($"{where}: no lines.", d);
    }

    private static TEnum EnumCell<TEnum>(CsvRow row, string column, TEnum current, string where, ContentImportReport report, DialogLineDefinition d)
        where TEnum : struct, Enum
    {
        if (!row.Has(column))
            return current;
        string text = row.Text(column).Trim();
        if (Enum.TryParse(text, true, out TEnum value) && Enum.IsDefined(typeof(TEnum), value))
            return value;
        report.Error($"{where}: {column} '{text}' isn't one of {string.Join(", ", Enum.GetNames(typeof(TEnum)))}.", d);
        return current;
    }

    protected override string[] ToRow(DialogLineDefinition d, ContentImportReport report) => new[]
    {
        d.Id, d.triggerKey, d.speakerKind.ToString(), d.speakerKey, d.channel.ToString(), d.tone.ToString(),
        JoinList(d.lines, d, "lines", report), TableCells.Num(d.weight), TableCells.Num(d.cooldownSeconds),
        d.systemId, d.portId,
    };
}

/// <summary>
/// dialog_replies.csv (step 13b). Columns: id, exchange_key (the opening line's trigger, e.g.
/// PortArrival), order, label, action (None, OpenSell, OpenBuy, OpenUpgrades, OpenRepairs,
/// OpenDeliveries), answer_trigger.
/// </summary>
public sealed class DialogReplyTable : ContentTable<DialogReplyDefinition>
{
    public override string FileName => "dialog_replies.csv";
    public override string ContentFolder => "DialogReplies";
    public override string[] Columns => new[] { "id", "exchange_key", "order", "label", "action", "answer_trigger" };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Dialog Replies", priority = 57)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new DialogReplyTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Dialog Replies", priority = 76)]
    private static void ExportMenu() => ContentCsvImporter.Export(new DialogReplyTable());

    protected override void Apply(DialogReplyDefinition r, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("exchange_key")) r.exchangeKey = row.Text("exchange_key").Trim();
        r.order = TableCells.Int(row, "order", r.order, where, report);
        if (row.Has("label")) r.label = row.Text("label").Trim();
        if (row.Has("action"))
        {
            string text = row.Text("action").Trim();
            if (text.Length == 0)
                r.action = DialogAction.None;
            else if (Enum.TryParse(text, true, out DialogAction action) && Enum.IsDefined(typeof(DialogAction), action))
                r.action = action;
            else
                report.Error($"{where}: action '{text}' isn't one of {string.Join(", ", Enum.GetNames(typeof(DialogAction)))}.", r);
        }
        if (row.Has("answer_trigger")) r.answerTrigger = row.Text("answer_trigger").Trim();
        if (string.IsNullOrEmpty(r.exchangeKey) || string.IsNullOrEmpty(r.label))
            report.Error($"{where}: exchange_key and label are needed.", r);
    }

    protected override string[] ToRow(DialogReplyDefinition r, ContentImportReport report) =>
        new[] { r.Id, r.exchangeKey, TableCells.Num(r.order), r.label, r.action.ToString(), r.answerTrigger };
}
