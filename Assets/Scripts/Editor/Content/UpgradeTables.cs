using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

/// <summary>
/// upgrades.csv. Columns: id, name, description, slot (Cargo, MiningLaser, Tractor, Thrusters,
/// Hyperdrive, FuelTank, Cosmetic), tier, cost, prerequisite_id, sold_in_industries (|),
/// trade_in_rate, damage_resistance, performance_floor, then one column per stat key (StatKeys:
/// cargo_units, mining_speed...). A number in a stat column sets that stat (design table
/// UpgradeStat); an empty cell means the part doesn't set it.
/// </summary>
public sealed class UpgradeTable : ContentTable<UpgradeDefinition>
{
    private static readonly string[] StatColumns = StatKeys.All.Keys.ToArray();

    /// <summary>Prerequisite id per upgrade, resolved after the whole file (it may point further down).</summary>
    private readonly Dictionary<UpgradeDefinition, (string id, int rowNumber)> pendingPrerequisites =
        new Dictionary<UpgradeDefinition, (string, int)>();

    public override string FileName => "upgrades.csv";
    public override string ContentFolder => "Upgrades";
    public override int ImportOrder => 50; // before ship_hulls.csv, which points at upgrades
    public override string[] Columns => new[]
    {
        "id", "name", "description", "slot", "tier", "cost", "prerequisite_id", "sold_in_industries",
        "trade_in_rate", "damage_resistance", "performance_floor",
    }.Concat(StatColumns).ToArray();

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Upgrades", priority = 45)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new UpgradeTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Upgrades", priority = 64)]
    private static void ExportMenu() => ContentCsvImporter.Export(new UpgradeTable());

    protected override void Apply(UpgradeDefinition u, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("name")) u.upgradeName = row.Text("name").Trim();
        if (row.Has("description")) u.description = row.Text("description").Trim();
        if (row.Has("slot"))
        {
            string text = row.Text("slot").Trim();
            if (Enum.TryParse(text, true, out UpgradeSlot slot) && Enum.IsDefined(typeof(UpgradeSlot), slot))
                u.slot = slot;
            else
                report.Error($"{where}: slot '{text}' isn't one of {string.Join(", ", Enum.GetNames(typeof(UpgradeSlot)))}; kept {u.slot}.", u);
        }
        u.tier = Math.Max(1, TableCells.Int(row, "tier", u.tier, where, report));
        u.cost = TableCells.Int(row, "cost", u.cost, where, report);
        u.tradeInRate = Math.Min(1f, TableCells.Float(row, "trade_in_rate", u.tradeInRate, where, report, FileName));
        u.damageResistance = Math.Min(1f, TableCells.Float(row, "damage_resistance", u.damageResistance, where, report, FileName));
        u.performanceFloor = Math.Min(1f, TableCells.Float(row, "performance_floor", u.performanceFloor, where, report, FileName));

        if (row.Has("prerequisite_id"))
            pendingPrerequisites[u] = (row.Text("prerequisite_id").Trim(), row.RowNumber);

        if (row.Has("sold_in_industries"))
        {
            var industries = ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<IndustryDefinition>());
            var list = new List<IndustryDefinition>();
            foreach (string id in row.List("sold_in_industries"))
            {
                if (industries.TryGetValue(id, out IndustryDefinition industry))
                    list.Add(industry);
                else
                    report.Error($"{where}: unknown industry '{id}' in sold_in_industries.", u);
            }
            u.soldInIndustries = list.ToArray();
        }

        foreach (string key in StatColumns)
        {
            if (!row.Has(key))
                continue;
            string text = row.Text(key).Trim();
            u.stats.RemoveAll(s => s == null || s.key == key);
            if (text.Length == 0)
                continue;
            if (!row.TryFloat(key, out float value))
            {
                report.Error($"{where}: {key} '{text}' is not a number; stat left out.", u);
                continue;
            }
            u.stats.Add(new UpgradeStat(key, value));
            if (StatKeys.All[key] != u.slot)
                report.Warn($"{where}: {key} is a {StatKeys.All[key]} stat but {u.Id} is a {u.slot} part; it won't do anything.", u);
        }
        u.stats.Sort((a, b) => Array.IndexOf(StatColumns, a.key).CompareTo(Array.IndexOf(StatColumns, b.key)));
    }

    protected override void AfterImport(List<UpgradeDefinition> imported, ContentImportReport report)
    {
        var byId = ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<UpgradeDefinition>());
        foreach (var pair in pendingPrerequisites)
        {
            UpgradeDefinition u = pair.Key;
            string id = pair.Value.id;
            string where = $"{FileName} row {pair.Value.rowNumber}";
            UpgradeDefinition before = u.prerequisite;
            if (id.Length == 0)
                u.prerequisite = null;
            else if (byId.TryGetValue(id, out UpgradeDefinition pre) && pre != u)
                u.prerequisite = pre;
            else
                report.Error($"{where}: unknown prerequisite_id '{id}'; kept {(u.prerequisite != null ? u.prerequisite.Id : "none")}.", u);

            if (u.prerequisite != null && u.prerequisite.slot == u.slot && u.prerequisite.tier >= u.tier)
                report.Warn($"{where}: {u.Id} (tier {u.tier}) needs {u.prerequisite.Id} (tier {u.prerequisite.tier}) in the same slot; the store treats it as already beaten.", u);
            if (before != u.prerequisite)
                EditorUtility.SetDirty(u);
        }
        pendingPrerequisites.Clear();
    }

    protected override string[] ToRow(UpgradeDefinition u, ContentImportReport report)
    {
        var cells = new List<string>
        {
            u.Id,
            u.upgradeName,
            u.description,
            u.slot.ToString(),
            TableCells.Num(u.tier),
            TableCells.Num(u.cost),
            u.prerequisite != null ? u.prerequisite.Id : "",
            JoinList(u.soldInIndustries?.Where(i => i != null).Select(i => i.Id).ToArray(), u, "sold_in_industries", report),
            TableCells.Num(u.tradeInRate),
            TableCells.Num(u.damageResistance),
            TableCells.Num(u.performanceFloor),
        };
        foreach (string key in StatColumns)
            cells.Add(u.TryGetStat(key, out float value) ? TableCells.Num(value) : "");
        foreach (UpgradeStat s in u.stats)
            if (s != null && !StatKeys.All.ContainsKey(s.key))
                report.Warn($"{u.Id}: stat '{s.key}' has no column, so it isn't exported.", u);
        return cells.ToArray();
    }
}

/// <summary>
/// ship_hulls.csv. Columns: id, name, crew_seats, base_cargo_units, base_fuel, base_hull_hp,
/// starting_part_ids (| upgrade ids, at most one per slot).
/// </summary>
public sealed class ShipHullTable : ContentTable<ShipHullDefinition>
{
    public override string FileName => "ship_hulls.csv";
    public override string ContentFolder => "Hulls";
    public override int ImportOrder => 60;
    public override string[] Columns => new[]
    {
        "id", "name", "crew_seats", "base_cargo_units", "base_fuel", "base_hull_hp", "starting_part_ids",
    };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Ship Hulls", priority = 46)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new ShipHullTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Ship Hulls", priority = 65)]
    private static void ExportMenu() => ContentCsvImporter.Export(new ShipHullTable());

    protected override void Apply(ShipHullDefinition h, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("name")) h.displayName = row.Text("name").Trim();
        h.crewSeats = Math.Max(1, Math.Min(2, TableCells.Int(row, "crew_seats", h.crewSeats, where, report)));
        h.baseCargoUnits = TableCells.Int(row, "base_cargo_units", h.baseCargoUnits, where, report);
        h.baseFuel = TableCells.Float(row, "base_fuel", h.baseFuel, where, report, FileName);
        h.baseHullHp = Math.Max(1f, TableCells.Float(row, "base_hull_hp", h.baseHullHp, where, report, FileName));

        if (row.Has("starting_part_ids"))
        {
            var upgrades = ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<UpgradeDefinition>());
            var parts = new List<UpgradeDefinition>();
            foreach (string id in row.List("starting_part_ids"))
            {
                if (!upgrades.TryGetValue(id, out UpgradeDefinition part))
                {
                    report.Error($"{where}: unknown starting part '{id}'. Import upgrades.csv first.", h);
                    continue;
                }
                if (parts.Any(p => p.slot == part.slot))
                {
                    report.Error($"{where}: two starting parts for the {part.slot} slot; '{id}' left out.", h);
                    continue;
                }
                parts.Add(part);
            }
            h.startingParts = parts.ToArray();
        }
    }

    protected override string[] ToRow(ShipHullDefinition h, ContentImportReport report) => new[]
    {
        h.Id,
        h.displayName,
        TableCells.Num(h.crewSeats),
        TableCells.Num(h.baseCargoUnits),
        TableCells.Num(h.baseFuel),
        TableCells.Num(h.baseHullHp),
        JoinList(h.startingParts?.Where(p => p != null).Select(p => p.Id).ToArray(), h, "starting_part_ids", report),
    };
}
