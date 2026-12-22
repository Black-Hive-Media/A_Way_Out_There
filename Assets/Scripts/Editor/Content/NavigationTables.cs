using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// jump_rings.csv (step 16b). Columns: id, system_id, name, x, y (position inside the system),
/// links (destination system ids separated by |).
/// </summary>
public sealed class JumpRingTable : ContentTable<JumpRingDefinition>
{
    public override string FileName => "jump_rings.csv";
    public override string ContentFolder => "JumpRings";
    public override string[] Columns => new[] { "id", "system_id", "name", "x", "y", "links" };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Jump Rings", priority = 58)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new JumpRingTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Jump Rings", priority = 77)]
    private static void ExportMenu() => ContentCsvImporter.Export(new JumpRingTable());

    protected override void Apply(JumpRingDefinition r, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        Dictionary<string, SolarSystemDefinition> systems = ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<SolarSystemDefinition>());
        r.system = TableCells.Ref(row, "system_id", r.system, systems, where, report);
        if (row.Has("name")) r.displayName = row.Text("name").Trim();
        r.position = new Vector2(Coordinate(row, "x", r.position.x, where, report), Coordinate(row, "y", r.position.y, where, report));
        if (row.Has("links"))
        {
            r.links.Clear();
            foreach (string part in row.Text("links").Split('|'))
            {
                string id = part.Trim();
                if (id.Length == 0)
                    continue;
                if (systems.TryGetValue(id, out SolarSystemDefinition to) && to != null)
                {
                    if (to == r.system)
                        report.Error($"{where}: links to its own system {id}.", r);
                    else
                        r.links.Add(to);
                }
                else
                    report.Error($"{where}: links to '{id}', which isn't a system id.", r);
            }
        }
        if (r.system == null)
            report.Error($"{where}: system_id is needed.", r);
        if (r.links.Count == 0)
            report.Warn($"{where}: has no links, so it goes nowhere.", r);
    }

    /// <summary>A position cell: any number, negative too. Empty keeps the current value.</summary>
    private static float Coordinate(CsvRow row, string column, float current, string where, ContentImportReport report)
    {
        if (!row.Has(column) || row.Text(column).Trim().Length == 0)
            return current;
        if (row.TryFloat(column, out float value))
            return value;
        report.Error($"{where}: {column} '{row.Text(column)}' is not a number; kept {current}.");
        return current;
    }

    protected override string[] ToRow(JumpRingDefinition r, ContentImportReport report)
    {
        var ids = new List<string>();
        foreach (SolarSystemDefinition s in r.links)
            if (s != null)
                ids.Add(s.Id);
        return new[]
        {
            r.Id, r.system != null ? r.system.Id : "", r.displayName,
            TableCells.Num(r.position.x), TableCells.Num(r.position.y), string.Join("|", ids),
        };
    }
}
