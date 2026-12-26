using System;
using System.Collections.Generic;

/// <summary>A player's Ship AI tone setting. Mixed is mostly helpful with a cheeky line now and then.</summary>
public enum ShipAiTone
{
    Helpful,
    Mixed,
    Cheeky,
}

/// <summary>Who is speaking to whom, and where: everything a line's conditions can check.</summary>
public struct DialogAsk
{
    public SpeakerKind speaker;
    /// <summary>A personality or passenger key; blank for the speaker kind's default lines.</summary>
    public string speakerKey;
    public string systemId;
    public string portId;
    /// <summary>The listening crew's tone setting (Ship AI lines only).</summary>
    public ShipAiTone tone;
    /// <summary>Who hears it, for cooldowns (a ship id).</summary>
    public string listenerId;
}

/// <summary>A chosen line with its tokens filled in. Empty when nothing matched or all were cooling down.</summary>
public readonly struct DialogLine
{
    public readonly string text;
    public readonly DialogChannel channel;

    public DialogLine(string text, DialogChannel channel)
    {
        this.text = text;
        this.channel = channel;
    }

    public bool IsEmpty => string.IsNullOrEmpty(text);
}

/// <summary>
/// Picks what a speaker says (step 13a): rows of dialog_lines.csv matching the trigger, speaker kind
/// and conditions, preferring the speaker's own key over the defaults, the crew's tone for Ship AI
/// lines, skipping rows still cooling down, then a weighted random row and a random variation.
/// Plain C#, so tests drive it with their own lines, clock and random.
/// </summary>
public sealed class DialogService
{
    /// <summary>How often Mixed picks a cheeky line (the old AI_Manager default).</summary>
    public const double MixedCheekyChance = 0.3;

    private readonly Func<IReadOnlyList<DialogLineDefinition>> lines;
    private readonly Func<double> now;
    private readonly Random random;
    private readonly Dictionary<(string listener, string row), double> lastSaid = new Dictionary<(string, string), double>();

    public DialogService(Func<IReadOnlyList<DialogLineDefinition>> lines, Func<double> now, Random random = null)
    {
        this.lines = lines;
        this.now = now;
        this.random = random ?? new Random();
    }

    public DialogLine Line(string trigger, DialogAsk ask, params (string key, string value)[] tokens)
    {
        DialogLineDefinition row = Choose(trigger, ask);
        if (row == null || row.lines == null || row.lines.Length == 0)
            return default;
        if (row.cooldownSeconds > 0f)
            lastSaid[(ask.listenerId ?? "", row.Id)] = now();
        return new DialogLine(Fill(row.lines[random.Next(row.lines.Length)], tokens), row.channel);
    }

    private DialogLineDefinition Choose(string trigger, DialogAsk ask)
    {
        var own = new List<DialogLineDefinition>();
        var defaults = new List<DialogLineDefinition>();
        foreach (DialogLineDefinition row in lines() ?? Array.Empty<DialogLineDefinition>())
        {
            if (row == null || row.triggerKey != trigger || row.speakerKind != ask.speaker)
                continue;
            if (!Matches(row.systemId, ask.systemId) || !Matches(row.portId, ask.portId))
                continue;
            if (string.IsNullOrEmpty(row.speakerKey))
                defaults.Add(row);
            else if (row.speakerKey == ask.speakerKey)
                own.Add(row);
        }
        List<DialogLineDefinition> pool = own.Count > 0 ? own : defaults;
        if (ask.speaker == SpeakerKind.ShipAI)
            pool = ByTone(pool, ask.tone);
        pool.RemoveAll(r => CoolingDown(r, ask.listenerId));
        return Weighted(pool);
    }

    private static bool Matches(string condition, string actual) =>
        string.IsNullOrEmpty(condition) || condition == actual;

    /// <summary>Rows in the wanted tone (plus Any rows); all of them if none are.</summary>
    private List<DialogLineDefinition> ByTone(List<DialogLineDefinition> pool, ShipAiTone setting)
    {
        DialogTone wanted = setting == ShipAiTone.Helpful ? DialogTone.Helpful
            : setting == ShipAiTone.Cheeky ? DialogTone.Cheeky
            : random.NextDouble() < MixedCheekyChance ? DialogTone.Cheeky : DialogTone.Helpful;
        List<DialogLineDefinition> toned = pool.FindAll(r => r.tone == wanted || r.tone == DialogTone.Any);
        return toned.Count > 0 ? toned : pool;
    }

    private bool CoolingDown(DialogLineDefinition row, string listener) =>
        row.cooldownSeconds > 0f
        && lastSaid.TryGetValue((listener ?? "", row.Id), out double at)
        && now() - at < row.cooldownSeconds;

    private DialogLineDefinition Weighted(List<DialogLineDefinition> pool)
    {
        double total = 0;
        foreach (DialogLineDefinition r in pool)
            total += Math.Max(0f, r.weight);
        if (total <= 0)
            return pool.Count > 0 ? pool[random.Next(pool.Count)] : null;
        double pick = random.NextDouble() * total;
        foreach (DialogLineDefinition r in pool)
        {
            pick -= Math.Max(0f, r.weight);
            if (pick < 0)
                return r;
        }
        return pool[pool.Count - 1];
    }

    /// <summary>Replaces each {key} with its value. The first value given for a key wins.</summary>
    public static string Fill(string text, params (string key, string value)[] tokens)
    {
        if (string.IsNullOrEmpty(text) || tokens == null)
            return text ?? "";
        foreach ((string key, string value) in tokens)
            if (!string.IsNullOrEmpty(key))
                text = text.Replace("{" + key + "}", value ?? "");
        return text;
    }
}

/// <summary>Trigger keys the code speaks with. Every one needs a row in dialog_lines.csv (DialogTests checks).</summary>
public static class DialogTriggers
{
    // Ship AI
    public const string GenericPickup = "GenericPickup";
    public const string PickedUpDirt = "PickedUpDirt";
    public const string PickedUpOutlaw = "PickedUpOutlaw";
    public const string CargoBayFull = "CargoBayFull";
    public const string CargoBayUpgradeNeeded = "CargoBayUpgradeNeeded";
    public const string CargoUpgraded = "CargoUpgraded";
    public const string ItemPerished = "ItemPerished";
    public const string ItemSold = "ItemSold";
    public const string BigProfit = "BigProfit";
    public const string PurchaseSuccess = "PurchaseSuccess";
    public const string InsufficientFunds = "InsufficientFunds";
    public const string AlreadyOwnAllUpgrades = "AlreadyOwnAllUpgrades";
    public const string LaserUpgraded = "LaserUpgraded";
    public const string RepairDone = "RepairDone";
    public const string SalvageInstalled = "SalvageInstalled";
    public const string AsteroidDestroyed = "AsteroidDestroyed";
    public const string GetBetterLaser = "GetBetterLaser";
    public const string LeavingMissionArea = "LeavingMissionArea";
    public const string PassengerResisting = "PassengerResisting";
    public const string IdleConversation = "IdleConversation";
    public const string BasicMovementControls = "BasicMovementControls";
    public const string HullWorn50 = "HullWorn50";
    public const string HullWorn25 = "HullWorn25";
    public const string PartWorn50 = "PartWorn50";
    public const string PartWorn25 = "PartWorn25";
    public const string CoPilotWelcome = "CoPilotWelcome";
    public const string ToneHelpful = "ToneHelpful";
    public const string ToneMixed = "ToneMixed";
    public const string ToneCheeky = "ToneCheeky";
    public const string DockAsking = "DockAsking";
    public const string DockedWith = "DockedWith";
    public const string DockDeclined = "DockDeclined";
    public const string DockNoAnswer = "DockNoAnswer";
    public const string DockDriftedAway = "DockDriftedAway";
    public const string Undocked = "Undocked";
    public const string OfferWithdrawn = "OfferWithdrawn";
    public const string DockTooFar = "DockTooFar";
    public const string DockTooFast = "DockTooFast";
    public const string DockBusy = "DockBusy";
    public const string DockAlreadyTalking = "DockAlreadyTalking";
    public const string DockCouldntCatchUp = "DockCouldntCatchUp";
    public const string TradePickCredits = "TradePickCredits";
    public const string TradeBought = "TradeBought";
    public const string TradeSold = "TradeSold";
    public const string GiftLoved = "GiftLoved";
    public const string GiftReceived = "GiftReceived";
    public const string TradeHoldFullOurs = "TradeHoldFullOurs";
    public const string TradeFuelLowOurs = "TradeFuelLowOurs";
    public const string TradeFuelLowTheirs = "TradeFuelLowTheirs";
    public const string TradeTankFullOurs = "TradeTankFullOurs";
    public const string TradeTankFullTheirs = "TradeTankFullTheirs";
    public const string TradeHoldFullTheirs = "TradeHoldFullTheirs";
    public const string TradeNoCreditsOurs = "TradeNoCreditsOurs";
    public const string TradeNoCreditsTheirs = "TradeNoCreditsTheirs";
    public const string TradeItemsGone = "TradeItemsGone";
    public const string TradeNotDocked = "TradeNotDocked";
    public const string TradeDeclined = "TradeDeclined";

    // Passengers
    public const string PassengerBoarding = "PassengerBoarding";
    public const string PassengerChatter = "PassengerChatter";
    public const string PassengerThanks = "PassengerThanks";

    // NPC traders
    public const string AnySalvage = "AnySalvage";
    public const string AnyMining = "AnyMining";
    public const string NoTip = "NoTip";
    public const string DockYes = "DockYes";
    public const string DockAsk = "DockAsk";
    public const string Deal = "Deal";
    public const string PayLess = "PayLess";
    public const string WantMore = "WantMore";
    public const string CantCarry = "CantCarry";
    public const string GiftThanks = "GiftThanks";
    public const string Chat = "Chat";
    public const string Bye = "Bye";

    // Port Control
    public const string PortWelcome = "PortWelcome";
    public const string PortFarewell = "PortFarewell";
    /// <summary>The arrival exchange's opening line ("What brings you in?"); dialog_replies.csv rows use it as their exchange key.</summary>
    public const string PortArrival = "PortArrival";
    /// <summary>The opening line for a worn ship ("You look a bit dinged up...").</summary>
    public const string PortArrivalWorn = "PortArrivalWorn";
    public const string PortAnswerSell = "PortAnswerSell";
    public const string PortAnswerBuy = "PortAnswerBuy";
    public const string PortAnswerUpgrades = "PortAnswerUpgrades";
    public const string PortAnswerRepairs = "PortAnswerRepairs";
    public const string PortAnswerDeliveries = "PortAnswerDeliveries";
    public const string PortAnswerVisiting = "PortAnswerVisiting";
    public const string PortAnswerLeave = "PortAnswerLeave";

    // Jump Rings and fuel (step 16b)
    public const string JumpRingOffer = "JumpRingOffer";
    public const string JumpStart = "JumpStart";
    public const string JumpArrived = "JumpArrived";
    public const string JumpOutOfRange = "JumpOutOfRange";
    public const string JumpNeedsFuel = "JumpNeedsFuel";
    public const string JumpStay = "JumpStay";
    public const string Refueled = "Refueled";
    /// <summary>Ship AI after a community goal hand-in (step 15). Tokens {points}, {credits}.</summary>
    public const string GoalHandedIn = "GoalHandedIn";
    /// <summary>A crew collected community goal bonuses on docking. Token: {credits}.</summary>
    public const string GoalBonusClaimed = "GoalBonusClaimed";
    /// <summary>Ship AI after the first find of an item or variant in the universe. Tokens: {item}, {credits}.</summary>
    public const string CodexFirstFind = "CodexFirstFind";
    /// <summary>An NPC Shuttle dropped a passenger off at a port in the crew's system. Tokens: {passenger}, {port}.</summary>
    public const string NpcPassengerDelivered = "NpcPassengerDelivered";
    public const string RefuelCantAfford = "RefuelCantAfford";
}
