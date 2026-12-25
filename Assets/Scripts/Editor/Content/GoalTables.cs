using System;
using System.Collections.Generic;
using UnityEditor;

/// <summary>
/// goals.csv (step 15). Columns: id, theme, title, story_intro, story_milestones (| three lines for
/// 25%, 50%, 75%), story_success, story_expired, accepted_item_ids (|), accepted_category_ids (|),
/// twist (None, Purity, GoodCondition, Salvaged, CollectedHere, RareFinds, DeliveredHere),
/// min_condition, dropoff_port_ids (|, all in one system), target_points_local, duration_hours_min,
/// duration_hours_max, contribution_premium, base_bonus, per_point_bonus, bonus_cap,
/// npc_contribution_cap, perk (None, RepairDiscount, FuelDiscount, UpgradeDiscount, SellBonus),
/// perk_amount, cosmetic_id (cosmetics.csv; every helping crew unlocks it). Story lines may use {system} and {port}. Every hand-in goal must be worth a starter
/// ship's trip (GoalTrips.WorthTheTrip); DeliveredHere goals are paid by passenger fares instead.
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
        "base_bonus", "per_point_bonus", "bonus_cap", "npc_contribution_cap", "perk", "perk_amount",
        "cosmetic_id",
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
                if (ports.TryGetValue(id, out SpacePortDefinition port) && port != null && port.Retired)
                    report.Error($"{where}: dropoff_port_ids has '{id}', which is retired; use '{port.retiredInto.Id}'.", g);
                else if (port != null)
                    g.dropoffPorts.Add(port);
                else
                    report.Error($"{where}: dropoff_port_ids has '{id}', which isn't a port id.", g);
            }
        }
        g.targetPointsLocal = TableCells.Int(row, "target_points_local", g.targetPointsLocal, where, report);
        g.durationHoursMin = TableCells.Float(row, "duration_hours_min", g.durationHoursMin, where, report, FileName);
        g.durationHoursMax = TableCells.Float(row, "duration_hours_max", g.durationHoursMax, where, report, FileName);
        g.contributionPremium = TableCells.Float(row, "contribution_premium", g.contributionPremium, where, report, FileName);
        g.baseBonus = TableCells.Int(row, "base_bonus", g.baseBonus, where, report);
        g.perPointBonus = TableCells.Int(row, "per_point_bonus", g.perPointBonus, where, report);
        g.bonusCap = TableCells.Int(row, "bonus_cap", g.bonusCap, where, report);
        g.npcContributionCap = TableCells.Float(row, "npc_contribution_cap", g.npcContributionCap, where, report, FileName);
        if (row.Has("perk"))
        {
            string text = row.Text("perk").Trim();
            if (text.Length == 0)
                g.perk = GoalPerk.None;
            else if (Enum.TryParse(text, true, out GoalPerk perk) && Enum.IsDefined(typeof(GoalPerk), perk))
                g.perk = perk;
            else
                report.Error($"{where}: perk '{text}' isn't one of {string.Join(", ", Enum.GetNames(typeof(GoalPerk)))}.", g);
        }
        g.perkAmount = TableCells.Float(row, "perk_amount", g.perkAmount, where, report, FileName);
        g.cosmetic = TableCells.Ref(row, "cosmetic_id", g.cosmetic,
            ContentEditorUtility.IndexById(ContentEditorUtility.FindAll<CosmeticDefinition>()), where, report);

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
        if (g.baseBonus < 0 || g.perPointBonus < 0 || g.bonusCap < g.baseBonus)
            report.Error($"{where}: base_bonus and per_point_bonus can't be negative, and bonus_cap must be at least base_bonus.", g);
        if (g.npcContributionCap < 0f || g.npcContributionCap > 1f)
            report.Error($"{where}: npc_contribution_cap is a share of the target, from 0 to 1.", g);
        if (g.perk != GoalPerk.None && (g.perkAmount <= 0f || g.perkAmount > 0.5f))
            report.Error($"{where}: perk_amount is a share from above 0 to 0.5 (0.1 = 10%).", g);
        if (g.cosmetic == null)
            report.Warn($"{where}: no cosmetic_id, so helping crews get only the badge.", g);
        if (system != null && g.twist != GoalTwist.DeliveredHere && (g.acceptedItems.Count > 0 || g.acceptedCategoryIds.Count > 0))
            CheckWorthTheTrip(g, where, report);
    }

    /// <summary>Rejects a goal a starter ship can't make a profitable trip for (Docs/DataDesign.md, "Worth the trip").</summary>
    private static void CheckWorthTheTrip(GoalTemplateDefinition g, string where, ContentImportReport report)
    {
        ShipHullDefinition starter = null;
        foreach (ShipHullDefinition hull in ContentEditorUtility.FindAll<ShipHullDefinition>())
            if (starter == null || hull.baseCargoUnits < starter.baseCargoUnits)
                starter = hull;
        if (starter == null)
        {
            report.Warn($"{where}: no ship hull to check the trip with; import ship_hulls.csv first.", g);
            return;
        }
        UpgradeDefinition hyperdrive = starter.StartingPart(UpgradeSlot.Hyperdrive);
        float jumpRange = hyperdrive != null ? hyperdrive.EffectiveStat(StatKeys.JumpRange, 1f, 0f) : 0f;
        List<EconomySettings> allSettings = ContentEditorUtility.FindAll<EconomySettings>();
        EconomySettings settings = allSettings.Count > 0 ? allSettings[0] : EconomySettings.CreateDefaults();
        List<ItemSpawnDefinition> spawns = ContentEditorUtility.FindAll<ItemSpawnDefinition>();
        bool CanCollect(CollectibleItem item) =>
            spawns.Exists(s => s.item == item && s.minLaserTier <= 1 && (s.goal == null || s.goal == g));

        GoalTripCheck check = GoalTrips.WorthTheTrip(g, ContentEditorUtility.FindAll<CollectibleItem>(), starter.baseCargoUnits,
            ContentEditorUtility.FindAll<JumpRingDefinition>(), jumpRange, settings.fuelPerJumpUnit, settings.fuelPrice, CanCollect);
        if (check.item == null)
            report.Error($"{where}: a {starter.Id} can't carry any item this goal accepts.", g);
        else if (!check.worthIt)
            report.Error($"{where}: not worth the trip. A {starter.Id} bringing {check.item.Id} from {check.from.Id} earns " +
                $"{check.pay} + {check.bonus} bonus, but needs {check.Needed} ({GoalTrips.CostMargin}x fuel {check.fuelCost} + supplies {check.supplyCost}). " +
                "Raise contribution_premium or the bonus, or accept more items.", g);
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
            TableCells.Num(g.contributionPremium), TableCells.Num(g.baseBonus), TableCells.Num(g.perPointBonus),
            TableCells.Num(g.bonusCap), TableCells.Num(g.npcContributionCap), g.perk.ToString(), TableCells.Num(g.perkAmount),
            g.cosmetic != null ? g.cosmetic.Id : "",
        };
    }
}
