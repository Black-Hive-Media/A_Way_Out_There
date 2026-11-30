using System;
using System.Collections.Generic;

/// <summary>
/// The shared universe of one save slot: sim clock, item ledger and rolled-up item history.
/// Saved inside SaveData; markets, NPCs and the rest of the Save data table join it later.
/// </summary>
[Serializable]
public class UniverseState
{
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
    /// <summary>Upgrade purchases, trade-ins and repairs by every ship (design table ShipServiceLog).</summary>
    public List<ServiceLogRow> serviceLog = new List<ServiceLogRow>();
}
