using System.Collections.Generic;
using UnityEngine;

/// <summary>Why a ship can't take a Jump Ring link right now.</summary>
public enum JumpBlock
{
    None,
    /// <summary>The Hyperdrive's jump_range is shorter than the link.</summary>
    OutOfRange,
    /// <summary>Not enough fuel in the tank.</summary>
    NeedsFuel,
}

/// <summary>One link a ring offers a ship: where to, how far, what it costs, and whether it can go.</summary>
public struct JumpOption
{
    public SolarSystemDefinition destination;
    public float distance;
    public int fuelCost;
    public JumpBlock block;

    public bool CanJump => block == JumpBlock.None;
}

/// <summary>Jump Ring rules (step 16b), kept free of Unity objects so tests can read them.</summary>
public static class JumpRules
{
    /// <summary>Fuel for a jump: fuel_per_jump × distance, rounded up.</summary>
    public static int FuelCost(float distance, float fuelPerUnit) =>
        Mathf.Max(0, Mathf.CeilToInt(distance * fuelPerUnit - 0.0001f));

    public static JumpOption Option(SolarSystemDefinition from, SolarSystemDefinition to, float jumpRange, float fuel, float fuelPerUnit)
    {
        float distance = JumpRingDefinition.Distance(from, to);
        int cost = FuelCost(distance, fuelPerUnit);
        JumpBlock block = distance > jumpRange + 0.001f ? JumpBlock.OutOfRange
            : fuel + 0.001f < cost ? JumpBlock.NeedsFuel
            : JumpBlock.None;
        return new JumpOption { destination = to, distance = distance, fuelCost = cost, block = block };
    }

    /// <summary>Every link of a ring, in its order, for a ship with this range and fuel.</summary>
    public static List<JumpOption> Options(JumpRingDefinition ring, float jumpRange, float fuel, float fuelPerUnit)
    {
        var list = new List<JumpOption>();
        if (ring == null)
            return list;
        foreach (SolarSystemDefinition to in ring.links)
            if (to != null)
                list.Add(Option(ring.system, to, jumpRange, fuel, fuelPerUnit));
        return list;
    }

    /// <summary>Fuel a refill buys: as much as the tank takes and the wallet pays for (whole units).</summary>
    public static int RefuelUnits(float fuel, float fuelMax, int credits, float pricePerUnit)
    {
        int room = Mathf.Max(0, Mathf.FloorToInt(fuelMax - fuel + 0.0001f));
        if (pricePerUnit <= 0f)
            return room;
        int affordable = Mathf.Max(0, Mathf.FloorToInt(credits / pricePerUnit + 0.0001f));
        return Mathf.Min(room, affordable);
    }

    /// <summary>Credits for this many fuel units, rounded up.</summary>
    public static int RefuelCost(int units, float pricePerUnit) =>
        Mathf.Max(0, Mathf.CeilToInt(units * pricePerUnit - 0.0001f));
}
