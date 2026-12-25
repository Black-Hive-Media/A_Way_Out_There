using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// A community goal explained in plain words (step 15): what counts, where to find it, its rule,
/// where to hand it in and what it pays. Built from content, so it always matches the goal's data.
/// </summary>
public sealed class GoalBrief
{
    public string title = "";
    public string story = "";
    public string progress = "";
    /// <summary>"Space Junk (Dented Hatch, Broken Panels, Junk Bundle)".</summary>
    public string needs = "";
    /// <summary>One sentence per way to get accepted items.</summary>
    public readonly List<string> find = new List<string>();
    public string rule = "";
    public string handIn = "";
    public string pay = "";
    /// <summary>The system perk a met goal gives ("If it's met, Sol System gets 10% off repairs for 2 hours.").</summary>
    public string perk = "";
    /// <summary>The short version for the flight HUD: "Bring Space Junk from Blue System to Blue Harbor".</summary>
    public string oneLine = "";

    /// <summary>The goal board text (TextMeshPro rich text).</summary>
    public string FullText()
    {
        var lines = new List<string> { $"<b>{title}</b>  {progress}" };
        if (story.Length > 0) lines.Add(story);
        lines.Add($"<b>Needs:</b> {needs}");
        if (find.Count > 0)
        {
            lines.Add("<b>Where to find it:</b>");
            lines.AddRange(find.Select(f => $"• {f}"));
        }
        if (rule.Length > 0) lines.Add($"<b>Rules:</b> {rule}");
        lines.Add($"<b>Hand in:</b> {handIn} {pay}");
        if (perk.Length > 0) lines.Add($"<b>Thank-you:</b> {perk}");
        return string.Join("\n", lines);
    }
}

public static class GoalBriefs
{
    /// <param name="items">Every item in the game.</param>
    /// <param name="categories">Every item category (for their names).</param>
    /// <param name="spawns">Every spawn rule (where items float or which asteroids hold them).</param>
    /// <param name="portsSelling">The ports a crew can buy this item at.</param>
    /// <param name="perkHours">How long a met goal's system perk lasts (Economy Settings).</param>
    public static GoalBrief Build(GoalTemplateDefinition t, GoalState g, double secondsLeft,
        IEnumerable<CollectibleItem> items, IEnumerable<ItemCategoryDefinition> categories,
        IEnumerable<ItemSpawnDefinition> spawns, Func<CollectibleItem, IEnumerable<SpacePortDefinition>> portsSelling,
        float perkHours = 2f)
    {
        var brief = new GoalBrief { title = GoalService.Title(t, g) };
        if (t == null)
            return brief;
        SolarSystemDefinition home = t.System;
        string homeName = SystemName(home);
        bool collectedHere = t.twist == GoalTwist.CollectedHere;
        bool deliveredHere = t.twist == GoalTwist.DeliveredHere;

        brief.story = GoalService.Fill(t.storyIntro, t);
        brief.progress = g == null ? ""
            : g.status == GoalStatus.Met ? "Done! Thank you, everyone."
            : $"{g.points}/{g.targetPoints} points ({Mathf.RoundToInt(g.Progress * 100f)}%) · {GoalService.FormatTime(secondsLeft)} left";

        List<CollectibleItem> accepted = items.Where(i => i != null && !string.IsNullOrEmpty(i.Id) && t.Accepts(i))
            .OrderBy(i => i.Id, StringComparer.Ordinal).ToList();

        // Needs: each category with its items, then items named on their own.
        var categoryNames = new List<string>();
        var needs = new List<string>();
        foreach (string categoryId in t.acceptedCategoryIds)
        {
            ItemCategoryDefinition category = categories.FirstOrDefault(c => c != null && c.Id == categoryId);
            string name = category != null && !string.IsNullOrWhiteSpace(category.displayName) ? category.displayName : categoryId;
            categoryNames.Add(name);
            string[] members = accepted.Where(i => i.CategoryId == categoryId).Select(NameOf).ToArray();
            needs.Add(members.Length > 0 ? $"{name} ({string.Join(", ", members)})" : name);
        }
        foreach (CollectibleItem item in t.acceptedItems)
            if (item != null && !t.acceptedCategoryIds.Contains(item.CategoryId))
            {
                needs.Add(NameOf(item));
                categoryNames.Add(NameOf(item));
            }
        brief.needs = string.Join("; ", needs);

        // Where to find it: group items by how and where they turn up.
        int systemCount = spawns.Where(s => s != null && s.system != null).Select(s => s.system).Distinct().Count();
        var groups = new Dictionary<(ItemSpawnDefinition.Source kind, bool goalOnly, string systems), SortedSet<string>>();
        foreach (CollectibleItem item in accepted)
        {
            var byKind = new Dictionary<(ItemSpawnDefinition.Source, bool), SortedSet<string>>();
            foreach (ItemSpawnDefinition s in spawns)
            {
                if (s == null || s.item != item || (s.goal != null && s.goal != t))
                    continue;
                if (collectedHere && s.system != home)
                    continue;
                ItemSpawnDefinition.Source kind = s.source == ItemSpawnDefinition.Source.DebrisField
                    ? ItemSpawnDefinition.Source.DebrisField : ItemSpawnDefinition.Source.AsteroidTiny;
                var key = (kind, s.goal != null);
                if (!byKind.TryGetValue(key, out SortedSet<string> systems))
                    byKind[key] = systems = new SortedSet<string>(StringComparer.Ordinal);
                systems.Add(s.system != null ? SystemName(s.system) : "every system");
            }
            foreach (KeyValuePair<(ItemSpawnDefinition.Source kind, bool goalOnly), SortedSet<string>> pair in byKind)
            {
                string where = systemCount > 1 && pair.Value.Count >= systemCount ? "every system" : Join(pair.Value);
                var key = (pair.Key.kind, pair.Key.goalOnly, where);
                if (!groups.TryGetValue(key, out SortedSet<string> names))
                    groups[key] = names = new SortedSet<string>(StringComparer.Ordinal);
                names.Add(NameOf(item));
            }
        }
        foreach (var pair in groups.OrderBy(p => p.Key.kind).ThenBy(p => p.Key.systems, StringComparer.Ordinal))
        {
            string what = Join(pair.Value);
            string line = pair.Key.kind == ItemSpawnDefinition.Source.DebrisField
                ? $"Pick up floating {what} with your tractor beam in {pair.Key.systems}."
                : $"Mine asteroids with your laser for {what} in {pair.Key.systems}.";
            if (pair.Key.goalOnly)
                line += " They only float there while this goal runs.";
            brief.find.Add(line);
        }
        if (deliveredHere)
            brief.find.Add("Take passengers from any port's delivery board.");
        if (!collectedHere && !deliveredHere && portsSelling != null)
        {
            var byPort = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
            foreach (CollectibleItem item in accepted)
                foreach (SpacePortDefinition port in portsSelling(item) ?? Enumerable.Empty<SpacePortDefinition>())
                {
                    if (port == null || t.HasDropoff(port.Id))
                        continue;
                    string portName = $"{PortName(port)} ({SystemName(port.system)})";
                    if (!byPort.TryGetValue(portName, out SortedSet<string> names))
                        byPort[portName] = names = new SortedSet<string>(StringComparer.Ordinal);
                    names.Add(NameOf(item));
                }
            foreach (KeyValuePair<string, SortedSet<string>> pair in byPort)
                brief.find.Add($"Buy {Join(pair.Value)} at {pair.Key}.");
        }
        if (brief.find.Count == 0)
            brief.find.Add("Keep an eye out: these turn up now and then.");

        // Rules.
        string dropoffs = GoalService.DropoffNames(t);
        brief.rule = t.twist switch
        {
            GoalTwist.Purity => $"Pure and Glittering ore counts double. Items bought at {dropoffs} don't count.",
            GoalTwist.GoodCondition => $"Items at {Mathf.RoundToInt(t.minCondition * 100f)}% condition or better count double. Items bought at {dropoffs} don't count.",
            GoalTwist.Salvaged => $"Parts you salvage from debris count double. Items bought at {dropoffs} don't count.",
            GoalTwist.CollectedHere => $"Only things you pick up or mine in {homeName} count. Bought items don't.",
            GoalTwist.RareFinds => $"Only rarer finds count (Glittering, Pure, Pristine...); the rarer, the more points. Items bought at {dropoffs} don't count.",
            GoalTwist.DeliveredHere => $"Land your passengers at {dropoffs}, wherever their ticket said. They're happy to move here, and each one counts.",
            _ => $"Items bought at {dropoffs} don't count.",
        };
        brief.handIn = deliveredHere ? $"Fly them to {dropoffs} in {homeName}." : $"{dropoffs} in {homeName}.";
        string perkLabel = GoalService.PerkLabel(t, Join(categoryNames));
        if (perkLabel.Length > 0 && perkHours > 0f)
            brief.perk = $"If it's met, {homeName} gets {perkLabel} for {Hours(perkHours)}.";
        brief.pay = deliveredHere
            ? $"Each passenger pays their usual fare. If the goal is met in time, every crew that helped gets a bonus of {t.baseBonus:N0} credits " +
              $"plus {t.perPointBonus:N0} per point (up to {t.bonusCap:N0}), collected at any port."
            : $"Each hand-in pays {Mathf.RoundToInt(t.contributionPremium * 100f)}% of the item's price straight away. " +
            $"If the goal is met in time, every crew that helped gets a bonus of {t.baseBonus:N0} credits plus {t.perPointBonus:N0} per point " +
            $"(up to {t.bonusCap:N0}), collected at any port.";
        // Name the items when there are only one or two; otherwise their kinds.
        string needsShort = accepted.Count is > 0 and <= 2 ? JoinOr(accepted.Select(NameOf)) : Join(categoryNames);
        brief.oneLine = collectedHere ? $"Bring {needsShort} from {homeName} to {dropoffs}"
            : deliveredHere ? $"Fly passengers to {dropoffs}"
            : t.twist == GoalTwist.RareFinds ? $"Bring rare finds to {dropoffs}"
            : $"Bring {needsShort} to {dropoffs}";
        return brief;
    }

    private static string Hours(float hours) =>
        Mathf.Approximately(hours, 1f) ? "an hour" : Mathf.Approximately(hours, Mathf.Round(hours)) ? $"{Mathf.RoundToInt(hours)} hours" : $"{hours:0.#} hours";

    private static string NameOf(CollectibleItem item) =>
        string.IsNullOrWhiteSpace(item.itemName) ? item.name : item.itemName;

    private static string PortName(SpacePortDefinition port) =>
        string.IsNullOrWhiteSpace(port.displayName) ? port.name : port.displayName;

    private static string SystemName(SolarSystemDefinition system) =>
        system == null ? "" : string.IsNullOrWhiteSpace(system.displayName) ? system.name : system.displayName;

    /// <summary>"A", "A or B", "A, B or C".</summary>
    private static string JoinOr(IEnumerable<string> parts)
    {
        List<string> list = parts.ToList();
        return list.Count <= 1 ? string.Join("", list) : $"{string.Join(", ", list.Take(list.Count - 1))} or {list[list.Count - 1]}";
    }

    /// <summary>"A", "A and B", "A, B and C".</summary>
    private static string Join(IEnumerable<string> parts)
    {
        List<string> list = parts.ToList();
        return list.Count <= 1 ? string.Join("", list) : $"{string.Join(", ", list.Take(list.Count - 1))} and {list[list.Count - 1]}";
    }
}
