using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

/// <summary>
/// upgrades.csv. Columns: id, name, description, slot (Cargo, MiningLaser, Tractor, Thrusters,
/// Hyperdrive, FuelTank, Cosmetic), tier, cost, prerequisite_id, sold_in_industries (|),
/// sold_at_port_types (| PortType names such as Shipyard; empty = any), trade_in_rate, damage_resistance, performance_floor, then one column per stat key (StatKeys:
/// cargo_units, mining_speed...). A number in a stat column sets that stat (design table
/// UpgradeStat); an empty cell means the part doesn't set it. for_sale (true/false, empty = true)
/// is false for parts that only come from salvage.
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
        "sold_at_port_types", "trade_in_rate", "damage_resistance", "performance_floor", "for_sale",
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
        if (row.Has("for_sale"))
        {
            string text = row.Text("for_sale").Trim().ToLowerInvariant();
            if (text.Length == 0 || text == "true" || text == "yes" || text == "1")
                u.forSale = true;
            else if (text == "false" || text == "no" || text == "0")
                u.forSale = false;
            else
                report.Error($"{where}: for_sale '{row.Text("for_sale")}' isn't true or false; kept {u.forSale}.", u);
        }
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

        if (row.Has("sold_at_port_types"))
        {
            var types = new List<SpacePortDefinition.PortType>();
            foreach (string name in row.List("sold_at_port_types"))
            {
                if (Enum.TryParse(name, true, out SpacePortDefinition.PortType type) && Enum.IsDefined(typeof(SpacePortDefinition.PortType), type))
                {
                    if (!types.Contains(type))
                        types.Add(type);
                }
                else
                    report.Error($"{where}: port type '{name}' in sold_at_port_types isn't one of {string.Join(", ", Enum.GetNames(typeof(SpacePortDefinition.PortType)))}.", u);
            }
            u.soldAtPortTypes = types.ToArray();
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
            JoinList(u.soldAtPortTypes?.Select(t => t.ToString()).ToArray(), u, "sold_at_port_types", report),
            TableCells.Num(u.tradeInRate),
            TableCells.Num(u.damageResistance),
            TableCells.Num(u.performanceFloor),
            u.forSale ? "" : "false",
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
/// ship_hulls.csv. Columns: id, name, crew_seats, base_cargo_units, base_fuel, performance_floor,
/// list_value, starting_part_ids
/// (| upgrade ids, at most one per slot).
/// </summary>
public sealed class ShipHullTable : ContentTable<ShipHullDefinition>
{
    public override string FileName => "ship_hulls.csv";
    public override string ContentFolder => "Hulls";
    public override int ImportOrder => 60;
    public override string[] Columns => new[]
    {
        "id", "name", "crew_seats", "base_cargo_units", "base_fuel", "performance_floor", "list_value", "starting_part_ids",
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
        h.performanceFloor = Math.Min(1f, TableCells.Float(row, "performance_floor", h.performanceFloor, where, report, FileName));
        h.listValue = TableCells.Int(row, "list_value", h.listValue, where, report);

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
        TableCells.Num(h.performanceFloor),
        TableCells.Num(h.listValue),
        JoinList(h.startingParts?.Where(p => p != null).Select(p => p.Id).ToArray(), h, "starting_part_ids", report),
    };
}

/// <summary>
/// wear_rules.csv. Columns: id, source (AsteroidBump, DebrisImpact, TractorOverheat), hull_wear,
/// part_wear (percent per unit of scale), part (empty, RandomPart, or a slot name),
/// scales_with (ImpactSpeed, PerEvent), min_impact_speed.
/// </summary>
public sealed class WearRuleTable : ContentTable<WearRuleDefinition>
{
    public override string FileName => "wear_rules.csv";
    public override string ContentFolder => "WearRules";
    public override string[] Columns => new[] { "id", "source", "hull_wear", "part_wear", "part", "scales_with", "min_impact_speed" };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Wear Rules", priority = 50)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new WearRuleTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Wear Rules", priority = 69)]
    private static void ExportMenu() => ContentCsvImporter.Export(new WearRuleTable());

    protected override void Apply(WearRuleDefinition w, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("source"))
        {
            string text = row.Text("source").Trim();
            if (Enum.TryParse(text, true, out WearRuleDefinition.Source source) && Enum.IsDefined(typeof(WearRuleDefinition.Source), source))
                w.source = source;
            else
                report.Error($"{where}: source '{text}' isn't one of {string.Join(", ", Enum.GetNames(typeof(WearRuleDefinition.Source)))}.", w);
        }
        w.hullWear = TableCells.Float(row, "hull_wear", w.hullWear, where, report, FileName);
        w.partWear = TableCells.Float(row, "part_wear", w.partWear, where, report, FileName);
        if (row.Has("part"))
        {
            string text = row.Text("part").Trim();
            if (text.Length == 0)
                w.partTarget = WearRuleDefinition.PartTarget.None;
            else if (string.Equals(text, "RandomPart", StringComparison.OrdinalIgnoreCase))
                w.partTarget = WearRuleDefinition.PartTarget.RandomPart;
            else if (Enum.TryParse(text, true, out UpgradeSlot slot) && Enum.IsDefined(typeof(UpgradeSlot), slot))
            {
                w.partTarget = WearRuleDefinition.PartTarget.Slot;
                w.slot = slot;
            }
            else
                report.Error($"{where}: part '{text}' isn't empty, RandomPart or a slot ({string.Join(", ", Enum.GetNames(typeof(UpgradeSlot)))}).", w);
        }
        if (row.Has("scales_with"))
        {
            string text = row.Text("scales_with").Trim();
            if (Enum.TryParse(text, true, out WearRuleDefinition.Scale scale) && Enum.IsDefined(typeof(WearRuleDefinition.Scale), scale))
                w.scalesWith = scale;
            else
                report.Error($"{where}: scales_with '{text}' isn't ImpactSpeed or PerEvent.", w);
        }
        w.minImpactSpeed = TableCells.Float(row, "min_impact_speed", w.minImpactSpeed, where, report, FileName);
    }

    protected override string[] ToRow(WearRuleDefinition w, ContentImportReport report) => new[]
    {
        w.Id,
        w.source.ToString(),
        TableCells.Num(w.hullWear),
        TableCells.Num(w.partWear),
        w.partTarget == WearRuleDefinition.PartTarget.None ? "" : w.partTarget == WearRuleDefinition.PartTarget.RandomPart ? "RandomPart" : w.slot.ToString(),
        w.scalesWith.ToString(),
        TableCells.Num(w.minImpactSpeed),
    };
}

/// <summary>repair_services.csv. Columns: id, port_type (Bounty, Settlement, Refinery, City), multiplier.</summary>
public sealed class RepairServiceTable : ContentTable<RepairServiceDefinition>
{
    public override string FileName => "repair_services.csv";
    public override string ContentFolder => "RepairServices";
    public override string[] Columns => new[] { "id", "port_type", "multiplier" };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Repair Services", priority = 51)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new RepairServiceTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Repair Services", priority = 70)]
    private static void ExportMenu() => ContentCsvImporter.Export(new RepairServiceTable());

    protected override void Apply(RepairServiceDefinition r, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("port_type"))
        {
            string text = row.Text("port_type").Trim();
            if (Enum.TryParse(text, true, out SpacePortDefinition.PortType type) && Enum.IsDefined(typeof(SpacePortDefinition.PortType), type))
                r.portType = type;
            else
                report.Error($"{where}: port_type '{text}' isn't one of {string.Join(", ", Enum.GetNames(typeof(SpacePortDefinition.PortType)))}.", r);
        }
        r.multiplier = TableCells.Float(row, "multiplier", r.multiplier, where, report, FileName);
    }

    protected override string[] ToRow(RepairServiceDefinition r, ContentImportReport report) =>
        new[] { r.Id, r.portType.ToString(), TableCells.Num(r.multiplier) };
}
