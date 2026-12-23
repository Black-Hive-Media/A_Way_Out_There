using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>item_categories.csv. Columns: id, name, handling (Trade, Deliver, Install), description.</summary>
public sealed class ItemCategoryTable : ContentTable<ItemCategoryDefinition>
{
    public override string FileName => "item_categories.csv";
    public override string ContentFolder => "ItemCategories";
    public override string[] Columns => new[] { "id", "name", "handling", "description" };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Item Categories", priority = 47)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new ItemCategoryTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Item Categories", priority = 66)]
    private static void ExportMenu() => ContentCsvImporter.Export(new ItemCategoryTable());

    protected override void Apply(ItemCategoryDefinition c, CsvRow row, ContentImportReport report)
    {
        if (row.Has("name")) c.displayName = row.Text("name").Trim();
        if (row.Has("description")) c.description = row.Text("description").Trim();
        if (row.Has("handling"))
        {
            string text = row.Text("handling").Trim();
            if (Enum.TryParse(text, true, out ItemCategoryDefinition.Handling handling) && Enum.IsDefined(typeof(ItemCategoryDefinition.Handling), handling))
                c.handling = handling;
            else
                report.Error($"{FileName} row {row.RowNumber}: handling '{text}' isn't Trade, Deliver or Install; kept {c.handling}.", c);
        }
    }

    protected override string[] ToRow(ItemCategoryDefinition c, ContentImportReport report) =>
        new[] { c.Id, c.displayName, c.handling.ToString(), c.description };
}

/// <summary>
/// item_variants.csv. Columns: id, item_id, name, value_multiplier, spawn_percent, condition_min,
/// condition_max, tint (#RRGGBB), prefab_override, world_sprite, icon (asset paths, or empty).
/// </summary>
public sealed class ItemVariantTable : ContentTable<ItemVariantDefinition>
{
    public override string FileName => "item_variants.csv";
    public override string ContentFolder => "ItemVariants";
    public override string[] Columns => new[]
    {
        "id", "item_id", "name", "value_multiplier", "spawn_percent", "condition_min", "condition_max", "tint", "prefab_override",
        "world_sprite", "icon",
    };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Item Variants", priority = 48)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new ItemVariantTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Item Variants", priority = 67)]
    private static void ExportMenu() => ContentCsvImporter.Export(new ItemVariantTable());

    protected override void Apply(ItemVariantDefinition v, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        v.item = TableCells.Ref(row, "item_id", v.item, ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<CollectibleItem>()), where, report);
        if (row.Has("name")) v.displayName = row.Text("name").Trim();
        v.valueMultiplier = Math.Max(0.01f, TableCells.Float(row, "value_multiplier", v.valueMultiplier, where, report, FileName));
        v.spawnPercent = Math.Min(100f, TableCells.Float(row, "spawn_percent", v.spawnPercent, where, report, FileName));
        v.conditionMin = Math.Min(1f, TableCells.Float(row, "condition_min", v.conditionMin, where, report, FileName));
        v.conditionMax = Math.Min(1f, TableCells.Float(row, "condition_max", v.conditionMax, where, report, FileName));
        if (v.conditionMin > v.conditionMax)
            report.Warn($"{where}: condition_min is above condition_max; they're used the other way round.", v);

        if (row.Has("tint"))
        {
            string text = row.Text("tint").Trim();
            if (text.Length == 0)
                v.tint = Color.white;
            else if (ColorUtility.TryParseHtmlString(text, out Color tint))
                v.tint = tint;
            else
                report.Error($"{where}: tint '{text}' isn't a colour like #FFE680; kept the old one.", v);
        }

        v.worldSprite = SpriteCell(row, "world_sprite", v.worldSprite, where, report, v);
        v.icon = SpriteCell(row, "icon", v.icon, where, report, v);

        if (row.Has("prefab_override"))
        {
            string path = row.Text("prefab_override").Trim();
            if (path.Length == 0)
                v.prefabOverride = null;
            else
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null)
                    v.prefabOverride = prefab;
                else
                    report.Error($"{where}: prefab_override '{path}' isn't a prefab (use the full path from Assets/); kept the old one.", v);
            }
        }
    }

    private static Sprite SpriteCell(CsvRow row, string column, Sprite current, string where, ContentImportReport report, UnityEngine.Object context)
    {
        if (!row.Has(column))
            return current;
        string path = row.Text(column).Trim();
        if (path.Length == 0)
            return null;
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
            report.Error($"{where}: {column} '{path}' isn't a sprite (use the full path from Assets/); kept the old one.", context);
        return sprite != null ? sprite : current;
    }

    protected override void AfterImport(List<ItemVariantDefinition> imported, ContentImportReport report)
    {
        foreach (var group in ContentEditorUtility.FindAll<ItemVariantDefinition>().Where(x => x.item != null).GroupBy(x => x.item))
        {
            float total = group.Sum(x => x.spawnPercent);
            if (total > 100f)
                report.Warn($"{FileName}: {group.Key.Id}'s variants add up to {total}% (over 100%), so it is never found plain; the variants share the finds by weight.", group.Key);
        }
    }

    protected override string[] ToRow(ItemVariantDefinition v, ContentImportReport report) => new[]
    {
        v.Id,
        v.item != null ? v.item.Id : "",
        v.displayName,
        TableCells.Num(v.valueMultiplier),
        TableCells.Num(v.spawnPercent),
        TableCells.Num(v.conditionMin),
        TableCells.Num(v.conditionMax),
        v.tint == Color.white ? "" : "#" + ColorUtility.ToHtmlStringRGB(v.tint),
        v.prefabOverride != null ? AssetDatabase.GetAssetPath(v.prefabOverride) : "",
        v.worldSprite != null ? AssetDatabase.GetAssetPath(v.worldSprite) : "",
        v.icon != null ? AssetDatabase.GetAssetPath(v.icon) : "",
    };
}

/// <summary>
/// item_spawns.csv. Columns: id, system_id, item_id, source (DebrisField, AsteroidTiny,
/// AsteroidSmall, AsteroidMedium, AsteroidLarge), weight, min_laser_tier, goal_id (optional: only
/// spawns while that community goal runs).
/// </summary>
public sealed class ItemSpawnTable : ContentTable<ItemSpawnDefinition>
{
    public override string FileName => "item_spawns.csv";
    public override string ContentFolder => "ItemSpawns";
    public override int ImportOrder => 160; // after goals.csv (goal_id)
    public override string[] Columns => new[] { "id", "system_id", "item_id", "source", "weight", "min_laser_tier", "goal_id" };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Item Spawns", priority = 49)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new ItemSpawnTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Item Spawns", priority = 68)]
    private static void ExportMenu() => ContentCsvImporter.Export(new ItemSpawnTable());

    protected override void Apply(ItemSpawnDefinition s, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        s.system = TableCells.Ref(row, "system_id", s.system, ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<SolarSystemDefinition>()), where, report);
        s.item = TableCells.Ref(row, "item_id", s.item, ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<CollectibleItem>()), where, report);
        if (s.item == null)
            report.Error($"{where}: item_id is empty; this rule spawns nothing.", s);
        if (row.Has("source"))
        {
            string text = row.Text("source").Trim();
            if (Enum.TryParse(text, true, out ItemSpawnDefinition.Source source) && Enum.IsDefined(typeof(ItemSpawnDefinition.Source), source))
                s.source = source;
            else
                report.Error($"{where}: source '{text}' isn't one of {string.Join(", ", Enum.GetNames(typeof(ItemSpawnDefinition.Source)))}; kept {s.source}.", s);
        }
        s.weight = Math.Max(1, TableCells.Int(row, "weight", s.weight, where, report));
        s.minLaserTier = Math.Max(1, TableCells.Int(row, "min_laser_tier", s.minLaserTier, where, report));
        s.goal = TableCells.Ref(row, "goal_id", s.goal, ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<GoalTemplateDefinition>()), where, report);
    }

    protected override string[] ToRow(ItemSpawnDefinition s, ContentImportReport report) => new[]
    {
        s.Id,
        s.system != null ? s.system.Id : "",
        s.item != null ? s.item.Id : "",
        s.source.ToString(),
        TableCells.Num(s.weight),
        TableCells.Num(s.minLaserTier),
        s.goal != null ? s.goal.Id : "",
    };
}
