using System.Collections.Generic;
using UnityEngine;

/// <summary>What makes a community goal's theme different (one rule per template).</summary>
public enum GoalTwist
{
    None,
    /// <summary>Points scale with the ore's purity and its variant (Pure, Glittering...).</summary>
    Purity,
    /// <summary>Items at min_condition or better count double.</summary>
    GoodCondition,
    /// <summary>Ship parts salvaged from debris count double.</summary>
    Salvaged,
    /// <summary>Only items collected or mined in the goal's own system count.</summary>
    CollectedHere,
    /// <summary>Only rarer variants count (Glittering, Pure, Pristine...); the rarer, the more points.</summary>
    RareFinds,
    /// <summary>
    /// Passengers count when they're delivered: while the goal runs, any port in its system is a fine
    /// place for a passenger's trip to end.
    /// </summary>
    DeliveredHere,
}

/// <summary>What a met goal gives its system for a while (goal_perk_hours in Economy Settings).</summary>
public enum GoalPerk
{
    None,
    /// <summary>Repairs cost perk_amount less (0.1 = 10% off).</summary>
    RepairDiscount,
    /// <summary>Fuel costs perk_amount less.</summary>
    FuelDiscount,
    /// <summary>Upgrades cost perk_amount less.</summary>
    UpgradeDiscount,
    /// <summary>Ports pay perk_amount more for the goal's items.</summary>
    SellBonus,
}

/// <summary>
/// A community goal's theme (a row of goals.csv, step 15): the story, what it accepts, where it's
/// handed in and how big it is. The scheduler starts goals from these; a running goal is a GoalState
/// in the save. Every drop-off port must be in the same system: that is the goal's system.
/// </summary>
[CreateAssetMenu(fileName = "goal_new", menuName = "Content/Goal Template")]
public class GoalTemplateDefinition : ContentDefinition
{
    [Tooltip("Theme key (construction, sniffles...). The same theme never runs twice in a row.")]
    public string theme = "";
    public string title = "";
    [TextArea] public string storyIntro = "";
    [Tooltip("Broadcast at 25%, 50% and 75%.")]
    public List<string> storyMilestones = new List<string>();
    [TextArea] public string storySuccess = "";
    [TextArea] public string storyExpired = "";

    [Tooltip("These items count, besides any item in the categories below.")]
    public List<CollectibleItem> acceptedItems = new List<CollectibleItem>();
    [Tooltip("Item category ids (cat_medical...): any item of these kinds counts.")]
    public List<string> acceptedCategoryIds = new List<string>();
    public GoalTwist twist = GoalTwist.None;
    [Tooltip("GoodCondition: items at this condition or better count double.")]
    [Range(0, 1)] public float minCondition = 0.8f;

    [Tooltip("Where items are handed in. All in one system.")]
    public List<SpacePortDefinition> dropoffPorts = new List<SpacePortDefinition>();
    [Tooltip("Points to meet the goal (local play).")]
    [Min(1)] public int targetPointsLocal = 40;
    [Tooltip("Real-time hours the goal runs, picked between min and max.")]
    [Min(0.1f)] public float durationHoursMin = 2f;
    [Min(0.1f)] public float durationHoursMax = 4f;
    [Tooltip("Each hand-in pays max(port buy price, base value) times this.")]
    [Min(1)] public float contributionPremium = 1.25f;

    [Header("Bonus when met (step 15b)")]
    [Tooltip("Every crew that helped gets at least this when the goal is met.")]
    [Min(0)] public int baseBonus = 200;
    [Tooltip("Plus this much per point the crew brought.")]
    [Min(0)] public int perPointBonus = 20;
    [Tooltip("No crew's bonus goes above this.")]
    [Min(0)] public int bonusCap = 1500;
    [Tooltip("NPC traders' hand-ins stop at this share of the target, so players do most of the work.")]
    [Range(0, 1)] public float npcContributionCap = 0.2f;

    [Header("System perk when met (step 15c)")]
    public GoalPerk perk = GoalPerk.None;
    [Tooltip("The perk's size: 0.1 = 10% off, or 10% more for the goal's items.")]
    [Range(0, 1)] public float perkAmount = 0.1f;

    [Header("Crew reward when met (step 15d)")]
    [Tooltip("The engine trail every helping crew unlocks, with the goal's badge.")]
    public CosmeticDefinition cosmetic;

    /// <summary>The goal's system: its first drop-off port's system.</summary>
    public SolarSystemDefinition System
    {
        get
        {
            foreach (SpacePortDefinition port in dropoffPorts)
                if (port != null && port.system != null)
                    return port.system;
            return null;
        }
    }

    public bool HasDropoff(string portId)
    {
        foreach (SpacePortDefinition port in dropoffPorts)
            if (port != null && port.Id == portId)
                return true;
        return false;
    }

    public bool Accepts(CollectibleItem item)
    {
        if (item == null)
            return false;
        if (acceptedItems.Contains(item))
            return true;
        return !string.IsNullOrEmpty(item.CategoryId) && acceptedCategoryIds.Contains(item.CategoryId);
    }
}
