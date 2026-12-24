using System;
using System.Collections.Generic;

/// <summary>
/// The shared universe of one save slot: sim clock, item ledger and rolled-up item history.
/// Saved inside SaveData; markets, NPCs and the rest of the Save data table join it later.
/// </summary>
[Serializable]
public class UniverseState
{
    /// <summary>When this universe began (ISO 8601 UTC). Empty for saves from before step 8b.</summary>
    public string createdAtUtc = "";
    /// <summary>Real seconds played in this universe (not counting pauses).</summary>
    public double playtimeSeconds;
    /// <summary>Random seed for the economy (events, NPC choices), so a universe replays the same way. 0 = not set yet.</summary>
    public int seed;
    public SimClock clock = new SimClock();
    public ItemLedger ledger = new ItemLedger();
    /// <summary>Totals for ledger rows of items no longer owned (see ItemLedger.RollUp).</summary>
    public List<ItemHistoryTotals> itemHistory = new List<ItemHistoryTotals>();
    /// <summary>Live stock and price per port and item (static settings are PortDemand content).</summary>
    public List<PortMarketRow> markets = new List<PortMarketRow>();
    /// <summary>Economy tick, NPC traders and market events.</summary>
    public EconomyState economy = new EconomyState();
    /// <summary>Every item and variant found so far, and who found it first (design table Codex).</summary>
    public List<CodexEntry> codex = new List<CodexEntry>();
    /// <summary>Upgrade purchases, trade-ins and repairs by every ship (design table ShipServiceLog).</summary>
    public List<ServiceLogRow> serviceLog = new List<ServiceLogRow>();
    /// <summary>Delivery contracts, aboard and delivered (design table DeliveryState).</summary>
    public List<DeliveryState> deliveries = new List<DeliveryState>();
    /// <summary>Community goals, running and finished, and the goal clock (step 15).</summary>
    public GoalBoardState goals = new GoalBoardState();
    /// <summary>Systems any crew in this save has been to; the galaxy map shows the rest as "?".</summary>
    public List<string> visitedSystemIds = new List<string>();
}

/// <summary>One item and variant found in this universe (design table Codex). Shared by every crew.</summary>
[Serializable]
public class CodexEntry
{
    public string itemId = "";
    /// <summary>Empty for the plain item.</summary>
    public string variantId = "";
    public string firstFoundByShipId = "";
    /// <summary>Sim time it was first found.</summary>
    public double firstFoundAt;
    public string systemId = "";
}

/// <summary>Adds codex entries for first finds.</summary>
public static class Codex
{
    /// <summary>The entry for this item and variant, or null if nobody has found one yet.</summary>
    public static CodexEntry Find(List<CodexEntry> codex, string itemId, string variantId)
    {
        variantId ??= "";
        foreach (CodexEntry e in codex)
            if (e != null && e.itemId == itemId && (e.variantId ?? "") == variantId)
                return e;
        return null;
    }

    /// <summary>Records a find. Returns the new entry if it was the first of its item and variant, else null.</summary>
    public static CodexEntry NoteFind(List<CodexEntry> codex, ItemInstance item, string shipId, double simTime)
    {
        if (item == null || string.IsNullOrEmpty(item.itemId) || Find(codex, item.itemId, item.variantId) != null)
            return null;
        var entry = new CodexEntry
        {
            itemId = item.itemId,
            variantId = item.variantId ?? "",
            firstFoundByShipId = shipId ?? "",
            firstFoundAt = simTime,
            systemId = item.acquiredSystemId ?? "",
        };
        codex.Add(entry);
        return entry;
    }
}
