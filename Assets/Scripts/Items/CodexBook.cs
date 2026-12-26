using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One Codex page: an item, or one of its variants, and its first find (null until someone finds one).</summary>
public sealed class CodexSlot
{
    public CollectibleItem item;
    /// <summary>Null for the plain item.</summary>
    public ItemVariantDefinition variant;
    public CodexEntry found;

    public bool IsFound => found != null;
    public string Name => variant != null ? variant.NameFor(item) : item.itemName;
}

/// <summary>
/// The Codex's pages, in order: items grouped by category (in the categories' order), cheapest
/// first, each followed by its variants from most to least common. Plus the hints shown for pages
/// nobody has found yet.
/// </summary>
public static class CodexBook
{
    public static List<CodexSlot> Slots(IEnumerable<CollectibleItem> items, IEnumerable<ItemVariantDefinition> variants,
        IList<string> categoryOrder, List<CodexEntry> codex)
    {
        int Rank(CollectibleItem i)
        {
            int at = categoryOrder != null ? categoryOrder.IndexOf(i.CategoryId) : -1;
            return at < 0 ? int.MaxValue : at;
        }

        List<ItemVariantDefinition> allVariants = variants.Where(v => v != null && v.item != null).ToList();
        var slots = new List<CodexSlot>();
        foreach (CollectibleItem item in items.Where(i => i != null && !string.IsNullOrEmpty(i.Id))
                     .OrderBy(Rank).ThenBy(i => i.CategoryId, StringComparer.Ordinal).ThenBy(i => i.baseValue).ThenBy(i => i.itemName, StringComparer.Ordinal))
        {
            slots.Add(new CodexSlot { item = item, found = Codex.Find(codex, item.Id, "") });
            foreach (ItemVariantDefinition v in allVariants.Where(v => v.item == item).OrderByDescending(v => v.spawnPercent).ThenBy(v => v.Id, StringComparer.Ordinal))
                slots.Add(new CodexSlot { item = item, variant = v, found = Codex.Find(codex, item.Id, v.Id) });
        }
        return slots;
    }

    /// <summary>Where to look for a page nobody has found: "Floats in the Red and Sol systems."</summary>
    public static string Hint(CodexSlot slot, IEnumerable<ItemSpawnDefinition> spawns, IEnumerable<CollectibleItem> items)
    {
        if (slot.variant != null)
        {
            int oneIn = slot.variant.spawnPercent > 0f ? Math.Max(2, (int)Math.Round(100f / slot.variant.spawnPercent)) : 0;
            string odds = oneIn > 0 ? $"About 1 in {oneIn} {slot.item.itemName} finds is this kind." : $"A rare kind of {slot.item.itemName}.";
            return $"{odds} {Hint(new CodexSlot { item = slot.item }, spawns, items)}";
        }

        List<ItemSpawnDefinition> mine = spawns.Where(s => s != null && s.item == slot.item && s.system != null).ToList();
        var parts = new List<string>();
        List<string> floats = SystemNames(mine.Where(s => s.source == ItemSpawnDefinition.Source.DebrisField && s.goal == null));
        if (floats.Count > 0)
            parts.Add($"Floats in the {Join(floats)} {(floats.Count == 1 ? "system" : "systems")}.");
        List<ItemSpawnDefinition> rocks = mine.Where(s => s.source != ItemSpawnDefinition.Source.DebrisField && s.goal == null).ToList();
        List<string> mined = SystemNames(rocks);
        if (mined.Count > 0)
            parts.Add($"Mined from asteroids in the {Join(mined)} {(mined.Count == 1 ? "system" : "systems")}{(rocks.All(s => s.minLaserTier > 1) ? " with a stronger laser" : "")}.");
        if (parts.Count == 0 && mine.Any(s => s.goal != null))
            parts.Add("Turns up during a community goal.");

        List<string> sources = items.Where(i => i != null && i.perishedItem == slot.item).Select(i => i.itemName).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (sources.Count > 0)
            parts.Add($"It's what's left of {Join(sources)} after too long aboard.");
        return parts.Count > 0 ? string.Join(" ", parts) : "Keep exploring!";
    }

    /// <summary>"1 h 12 m into this universe", from the universe's sim time.</summary>
    public static string When(double simSeconds)
    {
        int minutes = (int)Math.Floor(Math.Max(0, simSeconds) / 60.0);
        if (minutes < 1)
            return "in this universe's first minute";
        if (minutes < 60)
            return $"{minutes} m into this universe";
        return $"{minutes / 60} h {minutes % 60} m into this universe";
    }

    private static List<string> SystemNames(IEnumerable<ItemSpawnDefinition> spawns) =>
        spawns.Select(s => ShortName(s.system)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToList();

    /// <summary>"Red System" -> "Red".</summary>
    public static string ShortName(SolarSystemDefinition system)
    {
        string name = system != null && !string.IsNullOrWhiteSpace(system.displayName) ? system.displayName.Trim() : system != null ? system.Id : "";
        return name.EndsWith(" System", StringComparison.Ordinal) ? name.Substring(0, name.Length - " System".Length) : name;
    }

    private static string Join(List<string> names) =>
        names.Count <= 1 ? string.Join("", names) : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
}
