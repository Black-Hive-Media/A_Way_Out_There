using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Number and reference helpers shared by the economy CSV tables.</summary>
internal static class TableCells
{
    public static string Num(float value) => value.ToString("R", CultureInfo.InvariantCulture);
    public static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);

    public static float Float(CsvRow row, string column, float current, string where, ContentImportReport report, string file)
    {
        if (!row.Has(column) || row.Text(column).Trim().Length == 0)
            return current;
        if (row.TryFloat(column, out float value) && value >= 0)
            return value;
        report.Warn($"{where}: {column} '{row.Text(column)}' is not a number of 0 or more; kept {current}.");
        return current;
    }

    public static int Int(CsvRow row, string column, int current, string where, ContentImportReport report)
    {
        if (!row.Has(column) || row.Text(column).Trim().Length == 0)
            return current;
        if (row.TryInt(column, out int value) && value >= 0)
            return value;
        report.Warn($"{where}: {column} '{row.Text(column)}' is not a whole number of 0 or more; kept {current}.");
        return current;
    }

    /// <summary>Resolves an id column to an asset. Empty cell = null. Unknown id = error, keeps current.</summary>
    public static T Ref<T>(CsvRow row, string column, T current, Dictionary<string, T> byId, string where, ContentImportReport report) where T : ContentDefinition
    {
        if (!row.Has(column))
            return current;
        string id = row.Text(column).Trim();
        if (id.Length == 0)
            return null;
        if (byId.TryGetValue(id, out T asset))
            return asset;
        report.Error($"{where}: unknown {column} '{id}'.");
        return current;
    }
}

/// <summary>
/// npc_archetypes.csv. Columns: id, name, role (Trader or Shuttle; empty = Trader), name_pool (|-separated), cargo_units, speed,
/// allowed_categories (|), home_system_ids (|), min_profit_margin, max_credits, starting_credits,
/// population, personality_key, ship_sprite (asset path, e.g. Assets/Art/NPCShips/npc_ship_hauler.png),
/// ship_scale. Empty number cells keep the asset's value; an empty ship_sprite clears it.
/// </summary>
public sealed class NpcArchetypeTable : ContentTable<NpcTraderArchetype>
{
    public override string FileName => "npc_archetypes.csv";
    public override string ContentFolder => "NpcArchetypes";
    public override string[] Columns => new[]
    {
        "id", "name", "role", "name_pool", "cargo_units", "speed", "allowed_categories", "home_system_ids",
        "min_profit_margin", "max_credits", "starting_credits", "population", "personality_key",
        "ship_sprite", "ship_scale",
    };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/NPC Archetypes", priority = 43)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new NpcArchetypeTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/NPC Archetypes", priority = 62)]
    private static void ExportMenu() => ContentCsvImporter.Export(new NpcArchetypeTable());

    protected override void Apply(NpcTraderArchetype a, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("name")) a.displayName = row.Text("name").Trim();
        if (row.Has("role"))
        {
            string text = row.Text("role").Trim();
            if (text.Length == 0)
                a.role = NpcRole.Trader;
            else if (System.Enum.TryParse(text, true, out NpcRole role) && System.Enum.IsDefined(typeof(NpcRole), role))
                a.role = role;
            else
                report.Error($"{where}: role '{text}' isn't Trader or Shuttle.", a);
        }
        if (row.Has("name_pool")) a.namePool = row.List("name_pool");
        if (row.Has("allowed_categories")) a.allowedCategories = row.List("allowed_categories");
        if (row.Has("personality_key")) a.personalityKey = row.Text("personality_key").Trim();
        if (row.Has("home_system_ids"))
        {
            var systems = ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<SolarSystemDefinition>());
            var list = new List<SolarSystemDefinition>();
            foreach (string id in row.List("home_system_ids"))
            {
                if (systems.TryGetValue(id, out SolarSystemDefinition sys))
                    list.Add(sys);
                else
                    report.Error($"{where}: unknown home system '{id}'.", a);
            }
            a.homeSystems = list.ToArray();
        }

        a.cargoUnits = System.Math.Max(1, TableCells.Int(row, "cargo_units", a.cargoUnits, where, report));
        a.speed = System.Math.Max(0.01f, TableCells.Float(row, "speed", a.speed, where, report, FileName));
        a.minProfitMargin = TableCells.Float(row, "min_profit_margin", a.minProfitMargin, where, report, FileName);
        a.maxCredits = TableCells.Int(row, "max_credits", a.maxCredits, where, report);
        a.startingCredits = TableCells.Int(row, "starting_credits", a.startingCredits, where, report);
        a.population = TableCells.Int(row, "population", a.population, where, report);
        a.shipScale = System.Math.Max(0.05f, TableCells.Float(row, "ship_scale", a.shipScale, where, report, FileName));

        if (row.Has("ship_sprite"))
        {
            string path = row.Text("ship_sprite").Trim();
            if (path.Length == 0)
                a.shipSprite = null;
            else
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null)
                    a.shipSprite = sprite;
                else
                    report.Error($"{where}: ship_sprite '{path}' isn't a sprite (use the full path from Assets/, imported as Sprite (Single)); kept the old one.", a);
            }
        }
    }

    protected override string[] ToRow(NpcTraderArchetype a, ContentImportReport report) => new[]
    {
        a.Id,
        a.displayName,
        a.role.ToString(),
        JoinList(a.namePool, a, "name_pool", report),
        TableCells.Num(a.cargoUnits),
        TableCells.Num(a.speed),
        JoinList(a.allowedCategories, a, "allowed_categories", report),
        JoinList(a.homeSystems?.Where(s => s != null).Select(s => s.Id).ToArray(), a, "home_system_ids", report),
        TableCells.Num(a.minProfitMargin),
        TableCells.Num(a.maxCredits),
        TableCells.Num(a.startingCredits),
        TableCells.Num(a.population),
        a.personalityKey,
        a.shipSprite != null ? AssetDatabase.GetAssetPath(a.shipSprite) : "",
        TableCells.Num(a.shipScale),
    };
}

/// <summary>
/// market_events.csv. Columns: id, name, description, port_id, system_id, item_id, category_id,
/// price_multiplier, production_multiplier, consumption_multiplier, duration_seconds,
/// chance_per_hour, cooldown_seconds. Leave port_id and system_id empty for every port; leave
/// item_id and category_id empty for every item.
/// </summary>
public sealed class MarketEventTable : ContentTable<MarketEventDefinition>
{
    public override string FileName => "market_events.csv";
    public override string ContentFolder => "MarketEvents";
    public override string[] Columns => new[]
    {
        "id", "name", "description", "port_id", "system_id", "item_id", "category_id",
        "price_multiplier", "production_multiplier", "consumption_multiplier",
        "duration_seconds", "chance_per_hour", "cooldown_seconds",
    };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Market Events", priority = 44)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new MarketEventTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Market Events", priority = 63)]
    private static void ExportMenu() => ContentCsvImporter.Export(new MarketEventTable());

    protected override void Apply(MarketEventDefinition e, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("name")) e.displayName = row.Text("name").Trim();
        if (row.Has("description")) e.description = row.Text("description").Trim();
        if (row.Has("category_id")) e.categoryId = row.Text("category_id").Trim();

        e.port = TableCells.Ref(row, "port_id", e.port, ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<SpacePortDefinition>()), where, report);
        if (e.port != null && e.port.Retired)
            report.Error($"{where}: port_id '{e.port.Id}' is retired; use '{e.port.retiredInto.Id}'.", e);
        e.system = TableCells.Ref(row, "system_id", e.system, ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<SolarSystemDefinition>()), where, report);
        e.item = TableCells.Ref(row, "item_id", e.item, ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<CollectibleItem>()), where, report);
        if (e.port != null && e.system != null && e.port.system != e.system)
            report.Warn($"{where}: port_id '{e.port.Id}' isn't in system_id '{e.system.Id}'; the port wins.", e);

        e.priceMultiplier = TableCells.Float(row, "price_multiplier", e.priceMultiplier, where, report, FileName);
        e.productionMultiplier = TableCells.Float(row, "production_multiplier", e.productionMultiplier, where, report, FileName);
        e.consumptionMultiplier = TableCells.Float(row, "consumption_multiplier", e.consumptionMultiplier, where, report, FileName);
        e.durationSeconds = System.Math.Max(1f, TableCells.Float(row, "duration_seconds", e.durationSeconds, where, report, FileName));
        e.chancePerHour = TableCells.Float(row, "chance_per_hour", e.chancePerHour, where, report, FileName);
        e.cooldownSeconds = TableCells.Float(row, "cooldown_seconds", e.cooldownSeconds, where, report, FileName);
    }

    protected override string[] ToRow(MarketEventDefinition e, ContentImportReport report) => new[]
    {
        e.Id, e.displayName, e.description,
        e.port != null ? e.port.Id : "", e.system != null ? e.system.Id : "",
        e.item != null ? e.item.Id : "", e.item != null ? "" : e.categoryId,
        TableCells.Num(e.priceMultiplier), TableCells.Num(e.productionMultiplier), TableCells.Num(e.consumptionMultiplier),
        TableCells.Num(e.durationSeconds), TableCells.Num(e.chancePerHour), TableCells.Num(e.cooldownSeconds),
    };
}
