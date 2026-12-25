using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One side of a ship-to-ship trade (step 12): a crew's Ship or an NPC trader (NpcParty).
/// DockingService moves items, fuel and credits only through this.
/// </summary>
public interface ITradeParty
{
    /// <summary>Ship id (ship_1) or NPC id (npc_001). Parties are told apart by this.</summary>
    string Id { get; }
    string DisplayName { get; }
    bool IsNpc { get; }
    int Credits { get; }
    IReadOnlyList<ItemInstance> Cargo { get; }
    int CargoUnitsFree { get; }
    /// <summary>Where it is in the world now.</summary>
    Vector2 Position { get; }

    ItemInstance FindCargo(string instanceId);
    /// <summary>Takes the item off and returns it, or null if it isn't aboard.</summary>
    ItemInstance RemoveCargo(string instanceId);
    /// <summary>Puts the item aboard if it fits.</summary>
    bool AddCargo(ItemInstance item);
    bool TrySpendCredits(int cost);
    void AddCredits(int amount);

    /// <summary>Fuel aboard. An NPC trader reports a big supply it sells from.</summary>
    float Fuel { get; }
    /// <summary>The tank. An NPC trader reports 0: it has no tank to fill, so it never takes fuel.</summary>
    float FuelMax { get; }
    /// <summary>Uses fuel if there's enough; false (and nothing used) otherwise.</summary>
    bool TrySpendFuel(float amount);
    /// <summary>Adds fuel up to a full tank; returns how much went in.</summary>
    float AddFuel(float amount);
}

public static class TradeParties
{
    /// <summary>True if both are the same party (by id).</summary>
    public static bool Same(ITradeParty a, ITradeParty b) => a != null && b != null && a.Id == b.Id;
}
