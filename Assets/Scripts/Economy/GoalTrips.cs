using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What one trip to a goal is worth for a starter ship (the importer's "worth the trip" check).</summary>
public struct GoalTripCheck
{
    public bool worthIt;
    /// <summary>The accepted item that makes the best trip.</summary>
    public CollectibleItem item;
    /// <summary>The system the trip starts from: the farthest one within the jump limit.</summary>
    public SolarSystemDefinition from;
    public int pay;
    public int bonus;
    public int fuelCost;
    public int supplyCost;

    /// <summary>pay + bonus must reach this.</summary>
    public int Needed => Mathf.CeilToInt(GoalTrips.CostMargin * (fuelCost + supplyCost) - 0.0001f);
}

/// <summary>
/// Trip maths for community goals (step 15b), free of scene objects so tests and the importer can
/// use them: fuel along Jump Ring routes, the importer's worth-the-trip check and the per-trip
/// estimate on the goal board.
/// </summary>
public static class GoalTrips
{
    /// <summary>A trip must earn this many times its fuel and supplies.</summary>
    public const float CostMargin = 1.5f;
    /// <summary>The check starts from the farthest system within this many jumps.</summary>
    public const int MaxJumps = 4;

    /// <summary>
    /// The least fuel to fly from one system to another through Jump Rings a ship with this range can
    /// take, in at most maxJumps jumps. 0 for the same system, -1 if it can't get there.
    /// </summary>
    public static int RouteFuel(IEnumerable<JumpRingDefinition> rings, SolarSystemDefinition from, SolarSystemDefinition to,
        float jumpRange, float fuelPerUnit, int maxJumps = MaxJumps)
    {
        if (from == null || to == null)
            return -1;
        Dictionary<SolarSystemDefinition, int> best = Reach(rings, from, jumpRange, fuelPerUnit, maxJumps);
        return best.TryGetValue(to, out int fuel) ? fuel : -1;
    }

    /// <summary>Every system reachable from `from` within maxJumps, with the least fuel to get there.</summary>
    public static Dictionary<SolarSystemDefinition, int> Reach(IEnumerable<JumpRingDefinition> rings, SolarSystemDefinition from,
        float jumpRange, float fuelPerUnit, int maxJumps = MaxJumps)
    {
        var links = new List<(SolarSystemDefinition a, SolarSystemDefinition b, int fuel)>();
        if (rings != null)
            foreach (JumpRingDefinition ring in rings)
                if (ring != null && ring.system != null)
                    foreach (SolarSystemDefinition to in ring.links)
                        if (to != null && JumpRingDefinition.Distance(ring.system, to) <= jumpRange + 0.001f)
                            links.Add((ring.system, to, JumpRules.FuelCost(JumpRingDefinition.Distance(ring.system, to), fuelPerUnit)));

        var best = new Dictionary<SolarSystemDefinition, int>();
        if (from == null)
            return best;
        best[from] = 0;
        for (int jump = 0; jump < maxJumps; jump++)
        {
            var next = new Dictionary<SolarSystemDefinition, int>(best);
            foreach ((SolarSystemDefinition a, SolarSystemDefinition b, int fuel) in links)
                if (best.TryGetValue(a, out int start) && (!next.TryGetValue(b, out int known) || start + fuel < known))
                    next[b] = start + fuel;
            best = next;
        }
        return best;
    }

    /// <summary>
    /// The importer's check (Docs/DataDesign.md, "Worth the trip"): a starter ship fills its hold with
    /// the best accepted item and flies from the farthest system within MaxJumps to the goal and back.
    /// cargo × pay + bonus must reach CostMargin × (round-trip fuel + supplies). An item that floats or
    /// is mined somewhere costs nothing to supply; otherwise it's bought at its base value. A
    /// CollectedHere goal's items come from its own system, so it has no trip fuel.
    /// </summary>
    public static GoalTripCheck WorthTheTrip(GoalTemplateDefinition t, IEnumerable<CollectibleItem> items, int cargoUnits,
        IEnumerable<JumpRingDefinition> rings, float jumpRange, float fuelPerUnit, float fuelPrice, Func<CollectibleItem, bool> canCollect)
    {
        var result = new GoalTripCheck();
        SolarSystemDefinition system = t != null ? t.System : null;
        if (system == null || items == null)
            return result;

        result.from = system;
        int fuel = 0;
        if (t.twist != GoalTwist.CollectedHere)
            foreach (KeyValuePair<SolarSystemDefinition, int> pair in Reach(rings, system, jumpRange, fuelPerUnit))
                if (pair.Value > fuel || (pair.Value == fuel && result.from == system))
                {
                    fuel = pair.Value;
                    result.from = pair.Key;
                }
        result.fuelCost = Mathf.CeilToInt(2 * fuel * fuelPrice - 0.0001f);
        result.bonus = GoalService.Bonus(t, cargoUnits);

        int bestMargin = int.MinValue;
        foreach (CollectibleItem item in items)
        {
            if (item == null || !t.Accepts(item))
                continue;
            int units = cargoUnits / Math.Max(1, item.cargoUnitsRequired);
            if (units < 1)
                continue;
            int pay = units * GoalService.Price(t, item, 0);
            int supply = canCollect != null && canCollect(item) ? 0 : units * Mathf.Max(0, item.baseValue);
            int margin = pay + result.bonus - Mathf.CeilToInt(CostMargin * (result.fuelCost + supply) - 0.0001f);
            if (margin > bestMargin)
            {
                bestMargin = margin;
                result.item = item;
                result.pay = pay;
                result.supplyCost = supply;
            }
        }
        result.worthIt = result.item != null && bestMargin >= 0;
        return result;
    }

    /// <summary>"About +X credits per trip after fuel": a full hold at this pay per item, minus the round trip's fuel.</summary>
    public static int PerTrip(int cargoUnits, int payPerItem, int oneWayFuel, float fuelPrice) =>
        Math.Max(0, cargoUnits) * Math.Max(0, payPerItem) - Mathf.CeilToInt(2 * Math.Max(0, oneWayFuel) * fuelPrice - 0.0001f);
}
