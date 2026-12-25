using System;
using System.Collections.Generic;
using UnityEngine;

public enum GoalStatus
{
    Active,
    /// <summary>Target reached before the deadline. Its success story shows for a while, then the slot frees.</summary>
    Met,
    Expired,
}

/// <summary>One crew's hand-ins to one goal (design table GoalContribution).</summary>
[Serializable]
public class GoalContribution
{
    public string shipId = "";
    public int points;
    public int itemsCount;
    public int creditsPaid;
    /// <summary>Unix seconds (UTC).</summary>
    public double lastContributedAtUtc;
    /// <summary>An NPC trader's name; empty for a crew. NPCs get no bonus.</summary>
    public string npcName = "";

    public bool IsNpc => !string.IsNullOrEmpty(npcName);
}

/// <summary>A crew's bonus from a met goal (design table GoalReward), claimed at the next dock.</summary>
[Serializable]
public class GoalReward
{
    public string shipId = "";
    public int bonusCredits;
    /// <summary>The engine trail the crew unlocks (a cosmetics.csv id); empty = only the badge.</summary>
    public string cosmeticId = "";
    /// <summary>Unix seconds (UTC); 0 = not claimed yet.</summary>
    public double claimedAtUtc;

    public bool Claimed => claimedAtUtc > 0;
}

/// <summary>A running or finished community goal (design table GoalInstance). Times are Unix seconds (UTC).</summary>
[Serializable]
public class GoalState
{
    public string goalId = "";
    public string templateId = "";
    public string systemId = "";
    public string theme = "";
    public double startedAtUtc;
    public double deadlineUtc;
    /// <summary>When it was met or expired.</summary>
    public double endedAtUtc;
    public int targetPoints;
    public int points;
    public GoalStatus status;
    /// <summary>Quarters reached so far (0..4); 4 = met.</summary>
    public int milestonesReached;
    public List<GoalContribution> contributions = new List<GoalContribution>();
    /// <summary>One per crew that helped, made when the goal is met.</summary>
    public List<GoalReward> rewards = new List<GoalReward>();

    public float Progress => targetPoints > 0 ? Mathf.Clamp01(points / (float)targetPoints) : 0f;
}

/// <summary>The save's community goals: every goal so far, the goal clock and the last theme.</summary>
[Serializable]
public class GoalBoardState
{
    public List<GoalState> goals = new List<GoalState>();
    /// <summary>
    /// The latest real time seen (Unix seconds). Goal timers use this, so a device clock set
    /// backwards freezes them until it catches up.
    /// </summary>
    public double clockUtc;
    /// <summary>The theme of the goal that ended last; the next goal to start avoids it.</summary>
    public string lastTheme = "";
}

public enum GoalNewsKind { Started, Milestone, Met, Expired }

/// <summary>Something every crew hears about on comms.</summary>
public struct GoalNews
{
    public GoalNewsKind kind;
    public GoalState goal;
    public GoalTemplateDefinition template;
    /// <summary>25, 50 or 75 for a Milestone.</summary>
    public int percent;
    public string text;
}

/// <summary>Why an item can't be handed in to a goal.</summary>
public enum GoalRefusal
{
    None,
    NotWanted,
    /// <summary>Bought at one of the goal's own drop-off ports.</summary>
    BoughtHere,
    /// <summary>CollectedHere goals: it wasn't collected or mined in the goal's system.</summary>
    NotFromHere,
    /// <summary>A passenger on a delivery contract.</summary>
    OnDelivery,
    /// <summary>RareFinds goals: a plain item, not a rarer variant.</summary>
    NotRare,
}

/// <summary>
/// Community goals, kept locally in the save (step 15a): the scheduler that keeps two or three goals
/// running in different systems on the real-time clock, the hand-in rules, progress and milestone
/// news. A PlayFab-backed service can replace this one if the game goes online.
/// </summary>
public class GoalService
{
    public const int MaxActive = 3;
    public const int MinActive = 2;

    private readonly Func<UniverseState> universe;
    private readonly Func<IReadOnlyList<GoalTemplateDefinition>> templates;
    private readonly Func<double> deviceUtc;
    private readonly Func<EconomySettings> settings;
    private readonly System.Random random;

    /// <summary>A goal started, reached a milestone, was met or expired.</summary>
    public event Action<GoalNews> News;

    /// <param name="deviceUtc">The device clock in Unix seconds.</param>
    public GoalService(Func<UniverseState> universe, Func<IReadOnlyList<GoalTemplateDefinition>> templates,
        Func<double> deviceUtc, Func<EconomySettings> settings, int seed = 0)
    {
        this.universe = universe;
        this.templates = templates;
        this.deviceUtc = deviceUtc;
        this.settings = settings;
        random = seed != 0 ? new System.Random(seed) : new System.Random();
    }

    public static double UnixNow() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

    private GoalBoardState Board
    {
        get
        {
            UniverseState u = universe();
            return u.goals ??= new GoalBoardState();
        }
    }

    /// <summary>Goal time (Unix seconds): never goes backwards.</summary>
    public double Now => Board.clockUtc;

    private EconomySettings Settings => settings() ?? EconomySettings.CreateDefaults();
    private int TargetActive => Mathf.Clamp(Settings.activeGoals, MinActive, MaxActive);
    private double ShowcaseSeconds => Settings.goalShowcaseMinutes * 60.0;
    private double GapSeconds => Settings.goalStaggerMinutes * 60.0;
    private double PerkSeconds => Settings.goalPerkHours * 3600.0;

    // ---------------------------------------------------------------- Lookups

    public GoalTemplateDefinition Template(GoalState goal)
    {
        if (goal == null)
            return null;
        foreach (GoalTemplateDefinition t in templates())
            if (t != null && t.Id == goal.templateId)
                return t;
        return null;
    }

    /// <summary>True while the goal holds a slot: running, or met and still showing its success story.</summary>
    public bool Occupies(GoalState g, double now) =>
        g.status == GoalStatus.Active || (g.status == GoalStatus.Met && now < g.endedAtUtc + ShowcaseSeconds);

    /// <summary>The goals on the board: met ones still celebrating first, then running ones by deadline.</summary>
    public List<GoalState> Showing()
    {
        var list = new List<GoalState>();
        double now = Now;
        foreach (GoalState g in Board.goals)
            if (Occupies(g, now))
                list.Add(g);
        list.Sort((a, b) => a.status != b.status ? (a.status == GoalStatus.Met ? -1 : 1) : a.deadlineUtc.CompareTo(b.deadlineUtc));
        return list;
    }

    /// <summary>The running goal handed in at this port, or null.</summary>
    public GoalState GoalAt(string portId)
    {
        foreach (GoalState g in Board.goals)
            if (g.status == GoalStatus.Active && Template(g) is GoalTemplateDefinition t && t.HasDropoff(portId))
                return g;
        return null;
    }

    /// <summary>The goal shown in this system: met or running there, else null.</summary>
    public GoalState GoalIn(string systemId)
    {
        foreach (GoalState g in Showing())
            if (g.systemId == systemId)
                return g;
        return null;
    }

    public double SecondsLeft(GoalState g) => Math.Max(0, g.deadlineUtc - Now);

    /// <summary>True while a goal from this template is running (its cleanup junk floats).</summary>
    public bool IsRunning(string templateId)
    {
        foreach (GoalState g in Board.goals)
            if (g.status == GoalStatus.Active && g.templateId == templateId)
                return true;
        return false;
    }

    /// <summary>The crews that brought the most, best first.</summary>
    public static List<GoalContribution> TopCrews(GoalState g, int count)
    {
        var list = new List<GoalContribution>(g.contributions);
        list.Sort((a, b) => b.points.CompareTo(a.points));
        if (list.Count > count)
            list.RemoveRange(count, list.Count - count);
        return list;
    }

    // ---------------------------------------------------------------- System perks

    /// <summary>True while a met goal's perk still runs in its system.</summary>
    public bool PerkRunning(GoalState g)
    {
        GoalTemplateDefinition t = Template(g);
        return g != null && t != null && t.perk != GoalPerk.None && g.status == GoalStatus.Met && Now < g.endedAtUtc + PerkSeconds;
    }

    /// <summary>The goal whose perk runs in this system now (the latest met), or null.</summary>
    public GoalState PerkGoalIn(string systemId)
    {
        GoalState best = null;
        foreach (GoalState g in Board.goals)
            if (g.systemId == systemId && PerkRunning(g) && (best == null || g.endedAtUtc > best.endedAtUtc))
                best = g;
        return best;
    }

    public double PerkSecondsLeft(GoalState g) => g == null ? 0 : Math.Max(0, g.endedAtUtc + PerkSeconds - Now);

    /// <summary>
    /// The price factor a running perk gives in this system: below 1 for a discount of this kind,
    /// above 1 for a SellBonus on one of the goal's items, else 1.
    /// </summary>
    public float PerkFactor(string systemId, GoalPerk kind, CollectibleItem item = null)
    {
        if (kind == GoalPerk.None || string.IsNullOrEmpty(systemId))
            return 1f;
        GoalState g = PerkGoalIn(systemId);
        GoalTemplateDefinition t = Template(g);
        if (t == null || t.perk != kind)
            return 1f;
        if (kind == GoalPerk.SellBonus)
            return t.Accepts(item) ? 1f + t.perkAmount : 1f;
        return Mathf.Clamp01(1f - t.perkAmount);
    }

    /// <summary>"20% off fuel", "10% more for Refinable": short enough for the minimap.</summary>
    public static string PerkLabel(GoalTemplateDefinition t, string goalItems)
    {
        if (t == null || t.perk == GoalPerk.None)
            return "";
        int percent = Mathf.RoundToInt(t.perkAmount * 100f);
        return t.perk switch
        {
            GoalPerk.RepairDiscount => $"{percent}% off repairs",
            GoalPerk.FuelDiscount => $"{percent}% off fuel",
            GoalPerk.UpgradeDiscount => $"{percent}% off upgrades",
            GoalPerk.SellBonus => $"{percent}% more for {goalItems}",
            _ => "",
        };
    }

    private string PerkNews(GoalTemplateDefinition t)
    {
        string label = PerkLabel(t, "these items");
        SolarSystemDefinition system = t != null ? t.System : null;
        if (label.Length == 0 || system == null || PerkSeconds <= 0)
            return "";
        double hours = PerkSeconds / 3600.0;
        string length = Math.Abs(hours - Math.Round(hours)) < 0.01 ? (Math.Round(hours) == 1 ? "hour" : $"{Math.Round(hours)} hours") : FormatTime(PerkSeconds);
        return $" As a thank-you, {system.displayName} has {label} for the next {length}.";
    }

    // ---------------------------------------------------------------- Hand-in rules

    /// <summary>Whether this item can be handed in to the goal.</summary>
    /// <param name="valueMultiplier">The item's variant value multiplier (1 = the plain item).</param>
    public static GoalRefusal Check(GoalTemplateDefinition t, GoalState g, ItemInstance item, CollectibleItem definition, bool onDelivery,
        float valueMultiplier = 1f)
    {
        if (t == null || item == null || !t.Accepts(definition))
            return GoalRefusal.NotWanted;
        if (onDelivery)
            return GoalRefusal.OnDelivery;
        if (item.source == AcquisitionSource.Bought && t.HasDropoff(item.purchasedPortId))
            return GoalRefusal.BoughtHere;
        if (t.twist == GoalTwist.CollectedHere &&
            ((item.source != AcquisitionSource.Debris && item.source != AcquisitionSource.Mined) || item.acquiredSystemId != g.systemId))
            return GoalRefusal.NotFromHere;
        if (t.twist == GoalTwist.RareFinds && !IsRare(valueMultiplier))
            return GoalRefusal.NotRare;
        return GoalRefusal.None;
    }

    private static bool IsRare(float valueMultiplier) => valueMultiplier > 1.001f;

    /// <summary>
    /// Points an accepted item adds: 1, or 2 for a rarer variant (worth more than the plain item),
    /// then the template's twist.
    /// </summary>
    public static int Points(GoalTemplateDefinition t, ItemInstance item, CollectibleItem definition, float valueMultiplier)
    {
        int points = IsRare(valueMultiplier) ? 2 : 1;
        switch (t.twist)
        {
            case GoalTwist.RareFinds:
                // 1.3x (Pristine) = 3 points, 1.4x (Pure) = 4, 1.5x (Glittering) = 5.
                return Mathf.Max(1, Mathf.RoundToInt((valueMultiplier - 1f) * 10f));
            case GoalTwist.Purity:
                if (definition is RefinableItem ore)
                    return Mathf.Max(1, Mathf.CeilToInt(ore.purityPercentage / 100f * valueMultiplier - 0.0001f));
                return points;
            case GoalTwist.GoodCondition:
                return item.condition >= t.minCondition ? points * 2 : points;
            case GoalTwist.Salvaged:
                return definition is ShipPart && item.source == AcquisitionSource.Debris ? points * 2 : points;
            default:
                return points;
        }
    }

    /// <summary>A crew's bonus when the goal is met: base + per point, capped.</summary>
    public static int Bonus(GoalTemplateDefinition t, int points) =>
        t == null ? 0 : Math.Max(0, Math.Min(t.baseBonus + t.perPointBonus * Math.Max(0, points), t.bonusCap));

    /// <summary>Points NPC traders may still add before they reach their share of the target.</summary>
    public int NpcRoom(GoalState g)
    {
        GoalTemplateDefinition t = Template(g);
        if (g == null || t == null || g.status != GoalStatus.Active)
            return 0;
        int npcPoints = 0;
        foreach (GoalContribution c in g.contributions)
            if (c.IsNpc)
                npcPoints += c.points;
        return Math.Max(0, Mathf.FloorToInt(t.npcContributionCap * g.targetPoints + 0.0001f) - npcPoints);
    }

    /// <summary>What a hand-in pays at once: max(the port's buy price, base value) times the premium.</summary>
    public static int Price(GoalTemplateDefinition t, CollectibleItem definition, int portBuyPrice) =>
        Mathf.CeilToInt(Mathf.Max(portBuyPrice, definition != null ? definition.baseValue : 0) * (t != null ? t.contributionPremium : 1f));

    // ---------------------------------------------------------------- Contributing

    /// <summary>
    /// Adds a crew's hand-in to a running goal and sends milestone news (25%, 50%, 75%, then met).
    /// Paying and moving the item is the caller's job. Returns false if the goal isn't running, or an
    /// NPC's hand-in would go past the NPCs' share of the target.
    /// </summary>
    public bool Contribute(GoalState g, string shipId, int points, int credits, string npcName = "")
    {
        if (g == null || g.status != GoalStatus.Active || points <= 0)
            return false;
        if (!string.IsNullOrEmpty(npcName) && points > NpcRoom(g))
            return false;
        double now = Now;
        GoalContribution c = g.contributions.Find(x => x.shipId == shipId);
        if (c == null)
        {
            c = new GoalContribution { shipId = shipId ?? "", npcName = npcName ?? "" };
            g.contributions.Add(c);
        }
        c.points += points;
        c.itemsCount++;
        c.creditsPaid += credits;
        c.lastContributedAtUtc = now;
        g.points += points;

        int reached = Mathf.Min(4, Mathf.FloorToInt(g.Progress * 4f + 0.0001f));
        GoalTemplateDefinition t = Template(g);
        while (g.milestonesReached < reached)
        {
            g.milestonesReached++;
            if (g.milestonesReached < 4)
            {
                int percent = g.milestonesReached * 25;
                string story = t != null && t.storyMilestones.Count >= g.milestonesReached ? t.storyMilestones[g.milestonesReached - 1] : "";
                Announce(GoalNewsKind.Milestone, g, t, percent, $"{Title(t, g)} is {percent}% done! {Fill(story, t)}".Trim());
            }
            else
            {
                g.status = GoalStatus.Met;
                g.endedAtUtc = now;
                Board.lastTheme = g.theme;
                foreach (GoalContribution helper in g.contributions)
                    if (!helper.IsNpc)
                        g.rewards.Add(new GoalReward { shipId = helper.shipId, bonusCredits = Bonus(t, helper.points), cosmeticId = t != null && t.cosmetic != null ? t.cosmetic.Id : "" });
                string collect = g.rewards.Count == 0 ? ""
                    : t != null && t.cosmetic != null ? $" Every crew that helped can collect a bonus, a badge and the {t.cosmetic.displayName} engine trail at any port."
                    : " Every crew that helped can collect a bonus and a badge at any port.";
                Announce(GoalNewsKind.Met, g, t, 100, $"{Title(t, g)}: we did it! {Fill(t != null ? t.storySuccess : "", t)}{collect}{PerkNews(t)}".Trim());
            }
        }
        return true;
    }

    /// <summary>
    /// Marks this crew's unclaimed bonuses as claimed and returns them with their goals (oldest
    /// first). Paying is the caller's job.
    /// </summary>
    public List<(GoalState goal, GoalReward reward)> ClaimBonuses(string shipId)
    {
        var claimed = new List<(GoalState, GoalReward)>();
        double now = Math.Max(Now, 1);
        foreach (GoalState g in Board.goals)
            foreach (GoalReward r in g.rewards)
                if (!r.Claimed && r.shipId == shipId)
                {
                    r.claimedAtUtc = now;
                    claimed.Add((g, r));
                }
        return claimed;
    }

    /// <summary>Every reward this crew has from goals still on the board, claimed or not (oldest first).</summary>
    public List<(GoalState goal, GoalReward reward)> RewardsFor(string shipId)
    {
        var all = new List<(GoalState, GoalReward)>();
        foreach (GoalState g in Board.goals)
            foreach (GoalReward r in g.rewards)
                if (r.shipId == shipId)
                    all.Add((g, r));
        return all;
    }

    // ---------------------------------------------------------------- Scheduler

    /// <summary>
    /// Moves the goal clock on (never backwards), expires goals past their deadline, and starts new
    /// ones until enough are running. Safe to call every frame; cheap when nothing changes.
    /// </summary>
    public void Update()
    {
        GoalBoardState board = Board;
        double device = deviceUtc();
        if (device > board.clockUtc)
            board.clockUtc = device;
        double now = board.clockUtc;

        foreach (GoalState g in board.goals)
        {
            if (g.status != GoalStatus.Active || now < g.deadlineUtc)
                continue;
            g.status = GoalStatus.Expired;
            g.endedAtUtc = now;
            board.lastTheme = g.theme;
            GoalTemplateDefinition t = Template(g);
            Announce(GoalNewsKind.Expired, g, t, 0, $"{Title(t, g)} has closed. {Fill(t != null ? t.storyExpired : "", t)}".Trim());
        }

        int occupying = 0;
        foreach (GoalState g in board.goals)
            if (Occupies(g, now))
                occupying++;
        while (occupying < TargetActive && TryStart(now))
            occupying++;

        Prune(now);
    }

    private bool TryStart(double now)
    {
        GoalBoardState board = Board;
        var busySystems = new HashSet<string>();
        var busyThemes = new HashSet<string>();
        var deadlines = new List<double>();
        foreach (GoalState g in board.goals)
        {
            if (!Occupies(g, now))
                continue;
            busySystems.Add(g.systemId);
            busyThemes.Add(g.theme);
            if (g.status == GoalStatus.Active)
                deadlines.Add(g.deadlineUtc);
        }

        var fresh = new List<GoalTemplateDefinition>();
        var repeat = new List<GoalTemplateDefinition>();
        foreach (GoalTemplateDefinition t in templates())
        {
            SolarSystemDefinition system = t != null ? t.System : null;
            if (system == null || busySystems.Contains(system.Id) || busyThemes.Contains(t.theme))
                continue;
            (t.theme == board.lastTheme ? repeat : fresh).Add(t);
        }
        // No theme twice in a row, unless it's the only way to keep enough goals running.
        List<GoalTemplateDefinition> pool = fresh.Count > 0 ? fresh : repeat;
        if (pool.Count == 0)
            return false;

        GoalTemplateDefinition chosen = pool[random.Next(pool.Count)];
        double deadline = PickDeadline(now, chosen.durationHoursMin, chosen.durationHoursMax, deadlines, GapSeconds, random);
        var goal = new GoalState
        {
            goalId = $"{chosen.Id}_{(long)now}",
            templateId = chosen.Id,
            systemId = chosen.System.Id,
            theme = chosen.theme,
            startedAtUtc = now,
            deadlineUtc = deadline,
            targetPoints = Mathf.Max(1, chosen.targetPointsLocal),
            status = GoalStatus.Active,
        };
        board.goals.Add(goal);
        Announce(GoalNewsKind.Started, goal, chosen, 0,
            $"New community goal: {Title(chosen, goal)}! {Fill(chosen.storyIntro, chosen)} Hand in at {DropoffNames(chosen)}.".Trim());
        return true;
    }

    /// <summary>
    /// A deadline between min and max hours from now, at least `gap` seconds from every other running
    /// deadline. If no minute in the window is free, the one farthest from the others.
    /// </summary>
    public static double PickDeadline(double now, float minHours, float maxHours, IReadOnlyList<double> others, double gap, System.Random random)
    {
        double lo = now + Math.Max(0.1, minHours) * 3600.0;
        double hi = now + Math.Max(minHours, maxHours) * 3600.0;
        var free = new List<double>();
        double best = lo, bestDistance = -1;
        for (double t = lo; t <= hi + 0.001; t += 60.0)
        {
            double nearest = double.MaxValue;
            foreach (double o in others)
                nearest = Math.Min(nearest, Math.Abs(t - o));
            if (nearest >= gap)
                free.Add(t);
            if (nearest > bestDistance)
            {
                bestDistance = nearest;
                best = t;
            }
        }
        return free.Count > 0 ? free[random.Next(free.Count)] : best;
    }

    /// <summary>
    /// Keeps the goals still on the board, the last few finished ones, and finished ones with a bonus
    /// not yet claimed (up to a limit, so a crew that never docks again can't grow the save forever).
    /// </summary>
    private void Prune(double now)
    {
        const int keepFinished = 10;
        const int keepUnclaimed = 30;
        List<GoalState> goals = Board.goals;
        int finished = 0;
        for (int i = goals.Count - 1; i >= 0; i--)
        {
            if (Occupies(goals[i], now))
                continue;
            finished++;
            bool unclaimed = goals[i].rewards.Exists(r => !r.Claimed);
            if (finished > keepUnclaimed || (finished > keepFinished && !unclaimed))
                goals.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------------- Text

    private void Announce(GoalNewsKind kind, GoalState g, GoalTemplateDefinition t, int percent, string text) =>
        News?.Invoke(new GoalNews { kind = kind, goal = g, template = t, percent = percent, text = text });

    public static string Title(GoalTemplateDefinition t, GoalState g) =>
        t != null && !string.IsNullOrWhiteSpace(t.title) ? t.title : g.templateId;

    public static string DropoffNames(GoalTemplateDefinition t)
    {
        var names = new List<string>();
        foreach (SpacePortDefinition p in t.dropoffPorts)
            if (p != null)
                names.Add(string.IsNullOrWhiteSpace(p.displayName) ? p.name : p.displayName);
        return string.Join(" or ", names);
    }

    /// <summary>Fills {system} and {port} in a story line.</summary>
    public static string Fill(string text, GoalTemplateDefinition t)
    {
        if (string.IsNullOrEmpty(text) || t == null)
            return text ?? "";
        SolarSystemDefinition system = t.System;
        return text.Replace("{system}", system != null ? system.displayName : "").Replace("{port}", DropoffNames(t));
    }

    /// <summary>"1h 20m", "12m", "under a minute".</summary>
    public static string FormatTime(double seconds)
    {
        if (seconds < 60)
            return "under a minute";
        int minutes = (int)(seconds / 60);
        return minutes >= 60 ? $"{minutes / 60}h {minutes % 60:00}m" : $"{minutes}m";
    }
}

/// <summary>A hand-in, quoted or done: the points and credits, or why the item isn't taken.</summary>
public struct GoalHandIn
{
    public GoalRefusal refusal;
    public GoalState goal;
    public ItemInstance item;
    public int points;
    public int credits;

    public bool Accepted => refusal == GoalRefusal.None;
}
