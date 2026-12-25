using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>An NPC trader as a ship-to-ship trading partner (step 12b). Changes its saved NpcTraderState.</summary>
public class NpcParty : ITradeParty
{
    /// <summary>Fuel an NPC trader can sell in one go: more than any tank holds, so it can always fill a crew up.</summary>
    public const float FuelSupply = 1000f;

    private readonly Func<Vector2> position;

    public NpcTraderState Npc { get; }
    public NpcTraderArchetype Archetype { get; }

    public NpcParty(NpcTraderState npc, NpcTraderArchetype archetype, Func<Vector2> position)
    {
        Npc = npc;
        Archetype = archetype;
        this.position = position;
    }

    public string Id => Npc.id;
    public string DisplayName => Npc.name;
    public bool IsNpc => true;
    public int Credits => Npc.credits;
    public IReadOnlyList<ItemInstance> Cargo => Npc.cargo;
    public int CargoUnitsFree => Math.Max(0, (Archetype != null ? Archetype.cargoUnits : 0) - Npc.CargoUnitsUsed);
    public Vector2 Position => position != null ? position() : Vector2.zero;

    public ItemInstance FindCargo(string instanceId) => Npc.cargo.Find(i => i != null && i.instanceId == instanceId);

    public ItemInstance RemoveCargo(string instanceId)
    {
        ItemInstance item = FindCargo(instanceId);
        if (item == null)
            return null;
        Npc.cargo.Remove(item);
        item.shipId = "";
        return item;
    }

    public bool AddCargo(ItemInstance item)
    {
        if (item == null || FindCargo(item.instanceId) != null || Math.Max(1, item.CargoUnits) > CargoUnitsFree)
            return false;
        item.shipId = Npc.id;
        Npc.cargo.Add(item);
        return true;
    }

    public bool TrySpendCredits(int cost)
    {
        if (cost < 0 || Npc.credits < cost)
            return false;
        Npc.credits -= cost;
        return true;
    }

    public void AddCredits(int amount)
    {
        if (amount > 0)
            Npc.credits += amount;
    }

    public float Fuel => FuelSupply;
    public float FuelMax => 0f;
    public bool TrySpendFuel(float amount) => amount >= 0f && amount <= FuelSupply;
    public float AddFuel(float amount) => 0f;
}
