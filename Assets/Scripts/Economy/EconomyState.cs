using System;
using System.Collections.Generic;

/// <summary>
/// Saved state of the economy simulation: tick timing, NPC traders and market events.
/// Port stock and prices are UniverseState.markets.
/// </summary>
[Serializable]
public class EconomyState
{
    /// <summary>Sim time of the next tick; 0 = not scheduled yet.</summary>
    public double nextTickAt;
    /// <summary>Ticks run so far. With the universe seed, picks each tick's random numbers.</summary>
    public long tickCount;
    /// <summary>Number for the next NPC id (npc_001, npc_002...). Ids are never reused.</summary>
    public int nextNpcNumber = 1;

    public List<NpcTraderState> npcs = new List<NpcTraderState>();
    public List<ActiveMarketEvent> activeEvents = new List<ActiveMarketEvent>();
    /// <summary>When each ended event can start again.</summary>
    public List<TimedEntry> eventCooldowns = new List<TimedEntry>();
}

/// <summary>One NPC trader. Simulated by timers everywhere; NpcShipManager draws it as a ship while it's in the player's system.</summary>
[Serializable]
public class NpcTraderState
{
    public string id = "";
    public string archetypeId = "";
    public string name = "";
    public int credits;
    public List<ItemInstance> cargo = new List<ItemInstance>();
    /// <summary>System it is in (the system of the port it is flying to).</summary>
    public string systemId = "";
    /// <summary>Port it last left.</summary>
    public string originPortId = "";
    /// <summary>Port it is flying to.</summary>
    public string destinationPortId = "";
    public double departedAt;
    public double arriveAt;
    /// <summary>When it may trade at each port again.</summary>
    public List<TimedEntry> cooldowns = new List<TimedEntry>();
    /// <summary>A Shuttle's passengers (kept apart from cargo, so they're never sold or traded).</summary>
    public List<NpcPassenger> passengers = new List<NpcPassenger>();

    public int CargoUnitsUsed
    {
        get
        {
            int used = 0;
            foreach (ItemInstance item in cargo)
                if (item != null)
                    used += Math.Max(1, item.CargoUnits);
            return used;
        }
    }

    /// <summary>0 at departure, 1 on arrival (NpcShipPath places the visible ship from this).</summary>
    public float Progress(double now) =>
        arriveAt <= departedAt ? 1f : (float)Math.Max(0, Math.Min(1, (now - departedAt) / (arriveAt - departedAt)));

    public override string ToString() => $"{id} '{name}' ({archetypeId})";
}

/// <summary>A passenger an NPC Shuttle took from a port's delivery board.</summary>
[Serializable]
public class NpcPassenger
{
    /// <summary>The board contract (deliveries.csv row) they came from.</summary>
    public string deliveryId = "";
    public string name = "";
    public string destinationPortId = "";
    /// <summary>What the Shuttle is paid on arrival (the contract's base reward).</summary>
    public int reward;
    /// <summary>Sim time they came aboard.</summary>
    public double boardedAt;
}

[Serializable]
public class ActiveMarketEvent
{
    public string eventId = "";
    public double startedAt;
    public double endsAt;
}

/// <summary>A key and a sim time (cooldowns). A list rather than a dictionary so it's simple to read in the save.</summary>
[Serializable]
public class TimedEntry
{
    public string key = "";
    public double until;

    public static double Get(List<TimedEntry> list, string key)
    {
        foreach (TimedEntry e in list)
            if (e.key == key)
                return e.until;
        return 0;
    }

    public static void Set(List<TimedEntry> list, string key, double until)
    {
        foreach (TimedEntry e in list)
            if (e.key == key) { e.until = until; return; }
        list.Add(new TimedEntry { key = key, until = until });
    }

    /// <summary>Drops entries that have run out.</summary>
    public static void Prune(List<TimedEntry> list, double now) => list.RemoveAll(e => e == null || e.until <= now);
}
