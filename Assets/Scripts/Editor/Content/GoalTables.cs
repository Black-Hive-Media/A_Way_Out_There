using System;
using System.Collections.Generic;
using UnityEditor;

/// <summary>
/// goals.csv (step 15). Columns: id, theme, title, story_intro, story_milestones (| three lines for
/// 25%, 50%, 75%), story_success, story_expired, accepted_item_ids (|), accepted_category_ids (|),
/// twist (None, Purity, GoodCondition, Salvaged, CollectedHere), min_condition, dropoff_port_ids (|,
/// all in one system), target_points_local, duration_hours_min, duration_hours_max,
/// contribution_premium. Story lines may use {system} and {port}.
/// </summary>
public sealed class GoalTemplateTable : ContentTable<GoalTemplateDefinition>
{
    public override string FileName => "goals.csv";
    public override string ContentFolder => "Goals";
    public override int ImportOrder => 150; // after item_categories.csv; before item_spawns.csv, which points at goals
    public override string[] Columns => new[]
    {
        "id", "theme", "title", "story_intro", "story_milestones", "story_success", "story_expired",
        "accepted_item_ids", "accepted_category_ids", "twist", "min_condition", "dropoff_port_ids",
        "target_points_local", "duration_hours_min", "duration_hours_max", "contribution_premium",
    };

    [MenuItem(ContentEditorUtility.MenuRoot + "Import CSV/Goals", priority = 59)]
    private static void ImportMenu() => ContentCsvImporter.ImportSingle(new GoalTemplateTable());

    [MenuItem(ContentEditorUtility.MenuRoot + "Export CSV/Goals", priority = 78)]
    private static void ExportMenu() => ContentCsvImporter.Export(new GoalTemplateTable());

    protected override void Apply(GoalTemplateDefinition g, CsvRow row, ContentImportReport report)
    {
        string where = $"{FileName} row {row.RowNumber}";
        if (row.Has("theme")) g.theme = row.Text("theme").Trim();
        if (row.Has("title")) g.title = row.Text("title").Trim();
        if (row.Has("story_intro")) g.storyIntro = row.Text("story_intro").Trim();
        if (row.Has("story_milestones")) g.storyMilestones = new List<string>(row.List("story_milestones"));
        if (row.Has("story_success")) g.storySuccess = row.Text("story_success").Trim();
        if (row.Has("story_expired")) g.storyExpired = row.Text("story_expired").Trim();

        if (row.Has("accepted_item_ids"))
        {
            Dictionary<string, CollectibleItem> items = ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<CollectibleItem>());
            g.acceptedItems.Clear();
            foreach (string id in row.List("accepted_item_ids"))
            {
                if (items.TryGetValue(id, out CollectibleItem item) && item != null)
                    g.acceptedItems.Add(item);
                else
                    report.Error($"{where}: accepted_item_ids has '{id}', which isn't an item id.", g);
            }
        }
        if (row.Has("accepted_category_ids"))
        {
            Dictionary<string, ItemCategoryDefinition> categories = ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<ItemCategoryDefinition>());
            g.acceptedCategoryIds.Clear();
            foreach (string id in row.List("accepted_category_ids"))
            {
                if (categories.ContainsKey(id))
                    g.acceptedCategoryIds.Add(id);
                else
                    report.Error($"{where}: accepted_category_ids has '{id}', which isn't a category id.", g);
            }
        }
        if (row.Has("twist"))
        {
            string text = row.Text("twist").Trim();
            if (text.Length == 0)
                g.twist = GoalTwist.None;
            else if (Enum.TryParse(text, true, out GoalTwist twist) && Enum.IsDefined(typeof(GoalTwist), twist))
                g.twist = twist;
            else
                report.Error($"{where}: twist '{text}' isn't one of {string.Join(", ", Enum.GetNames(typeof(GoalTwist)))}.", g);
        }
        g.minCondition = TableCells.Float(row, "min_condition", g.minCondition, where, report, FileName);

        if (row.Has("dropoff_port_ids"))
        {
            Dictionary<string, SpacePortDefinition> ports = ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<SpacePortDefinition>());
            g.dropoffPorts.Clear();
            foreach (string id in row.List("dropoff_port_ids"))
            {
                if (ports.TryGetValue(id, out SpacePortDefinition port) && port != null)
                    g.dropoffPorts.Add(port);
                else
                    report.Error($"{where}: dropoff_port_ids has '{id}', which isn't a port id.", g);
            }
        }
        g.targetPointsLocal = TableCells.Int(row, "target_points_local", g.targetPointsLocal, where, report);
        g.durationHoursMin = TableCells.Float(row, "duration_hours_min", g.durationHoursMin, where, report, FileName);
        g.durationHoursMax = TableCells.Float(row, "duration_hours_max", g.durationHoursMax, where, report, FileName);
        g.contributionPremium = TableCells.Float(row, "contribution_premium", g.contributionPremium, where, report, FileName);

        Validate(g, where, report);
    }

    private static void Validate(GoalTemplateDefinition g, string where, ContentImportReport report)
    {
        if (string.IsNullOrWhiteSpace(g.theme))
            report.Error($"{where}: theme is needed (the same theme never runs twice in a row).", g);
        if (g.acceptedItems.Count == 0 && g.acceptedCategoryIds.Count == 0)
            report.Error($"{where}: accepts nothing; fill accepted_item_ids or accepted_category_ids.", g);
        if (g.dropoffPorts.Count == 0)
            report.Error($"{where}: needs at least one drop-off port.", g);
        SolarSystemDefinition system = g.System;
        if (g.dropoffPorts.Count > 0 && system == null)
            report.Error($"{where}: its drop-off ports have no system.", g);
        foreach (SpacePortDefinition port in g.dropoffPorts)
            if (port != null && port.system != system)
                report.Error($"{where}: drop-off port {port.Id} isn't in {(system != null ? system.Id : "the same system")}; a goal belongs to one system.", g);
        if (g.targetPointsLocal < 1)
            report.Error($"{where}: target_points_local must be 1 or more.", g);
        if (g.durationHoursMin <= 0f || g.durationHoursMax < g.durationHoursMin)
            report.Error($"{where}: duration_hours_min must be above 0 and no more than duration_hours_max.", g);
        if (g.contributionPremium < 1f)
            report.Error($"{where}: contribution_premium below 1 would pay less than the market.", g);
        if (g.storyMilestones.Count != 0 && g.storyMilestones.Count != 3)
            report.Warn($"{where}: story_milestones has {g.storyMilestones.Count} lines; it uses three (25%, 50%, 75%).", g);
    }

    protected override string[] ToRow(GoalTemplateDefinition g, ContentImportReport report)
    {
        var items = new List<string>();
        foreach (CollectibleItem item in g.acceptedItems)
            if (item != null)
                items.Add(item.Id);
        var ports = new List<string>();
        foreach (SpacePortDefinition port in g.dropoffPorts)
            if (port != null)
                ports.Add(port.Id);
        return new[]
        {
            g.Id, g.theme, g.title, g.storyIntro, JoinList(g.storyMilestones.ToArray(), g, "story_milestones", report),
            g.storySuccess, g.storyExpired, JoinList(items.ToArray(), g, "accepted_item_ids", report),
            JoinList(g.acceptedCategoryIds.ToArray(), g, "accepted_category_ids", report), g.twist.ToString(),
            TableCells.Num(g.minCondition), JoinList(ports.ToArray(), g, "dropoff_port_ids", report),
            TableCells.Num(g.targetPointsLocal), TableCells.Num(g.durationHoursMin), TableCells.Num(g.durationHoursMax),
            TableCells.Num(g.contributionPremium),
        };
    }
}
