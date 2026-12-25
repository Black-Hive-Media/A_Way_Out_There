using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// cosmetics.csv (step 15d). Columns: id, kind (Trail), name, flame (#RRGGBB, the engine flame's
/// colour), fade (#RRGGBB, the colour it fades to). Goals point at these through goals.csv cosmetic_id.
/// </summary>
public sealed class CosmeticTable : ContentTable<CosmeticDefinition>
{
    public override string FileName => "cosmetics.csv";
    public override string ContentFolder => "Cosmetics";
    public override int ImportOrder => 140; // before goals.csv, which points at cosmetics
    public override string[] Columns => new[] { "id", "kind", "name", "flame", "fade" };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Cosmetics", priority = 59)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new CosmeticTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Cosmetics", priority = 78)]
    private static void ExportMenu() => ContentCsvImporter.Export(new CosmeticTable());

    protected override void Apply(CosmeticDefinition c, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("kind") && row.Text("kind").Trim().Length > 0)
        {
            if (Enum.TryParse(row.Text("kind").Trim(), true, out CosmeticKind kind))
                c.kind = kind;
            else
                report.Error($"{where}: kind '{row.Text("kind")}' isn't one of {string.Join(", ", Enum.GetNames(typeof(CosmeticKind)))}.", c);
        }
        if (row.Has("name")) c.displayName = row.Text("name").Trim();
        c.flame = ColourCell(row, "flame", c.flame, where, report, c);
        c.fade = ColourCell(row, "fade", c.fade, where, report, c);
        if (string.IsNullOrEmpty(c.displayName))
            report.Error($"{where}: name is needed; crews see it in the Crew tab.", c);
    }

    private static Color ColourCell(CsvRow row, string column, Color current, string where, ContentImportReport report, CosmeticDefinition c)
    {
        if (!row.Has(column) || row.Text(column).Trim().Length == 0)
            return current;
        string text = row.Text(column).Trim();
        if (ColorUtility.TryParseHtmlString(text, out Color colour))
            return colour;
        report.Error($"{where}: {column} '{text}' isn't a colour like #FF9933; kept the old one.", c);
        return current;
    }

    protected override string[] ToRow(CosmeticDefinition c, ContentImportReport report) => new[]
    {
        c.Id, c.kind.ToString(), c.displayName,
        "#" + ColorUtility.ToHtmlStringRGB(c.flame), "#" + ColorUtility.ToHtmlStringRGB(c.fade),
    };
}
