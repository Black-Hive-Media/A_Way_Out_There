using System.Collections.Generic;
using UnityEngine;

/// <summary>A Jump Ring link between two systems, as the galaxy map draws it (one per pair).</summary>
public struct GalaxyLink
{
    public SolarSystemDefinition a;
    public SolarSystemDefinition b;
    public float distance;
    public int fuel;
    /// <summary>The ship's Hyperdrive reaches this far.</summary>
    public bool inRange;
}

/// <summary>A trip through Jump Rings: the systems in order (start first) and the fuel for every jump.</summary>
public class GalaxyRoute
{
    public readonly List<SolarSystemDefinition> stops = new List<SolarSystemDefinition>();
    public int fuel;

    public bool Found => stops.Count > 0;
    public int Jumps => Mathf.Max(0, stops.Count - 1);
    /// <summary>The system to jump to next, or null if already there (or no route).</summary>
    public SolarSystemDefinition NextStop => stops.Count > 1 ? stops[1] : null;

    public bool Uses(SolarSystemDefinition a, SolarSystemDefinition b)
    {
        for (int i = 0; i + 1 < stops.Count; i++)
            if ((stops[i] == a && stops[i + 1] == b) || (stops[i] == b && stops[i + 1] == a))
                return true;
        return false;
    }
}

/// <summary>
/// Galaxy map maths (free of scene objects, so tests can use it): the links to draw, the cheapest
/// route a Hyperdrive can fly, and which system a stick push picks.
/// </summary>
public static class GalaxyRoutes
{
    /// <summary>Every linked pair of systems once, with its fuel and whether this jump range reaches it.</summary>
    public static List<GalaxyLink> Links(IEnumerable<JumpRingDefinition> rings, float jumpRange, float fuelPerUnit)
    {
        var links = new List<GalaxyLink>();
        if (rings == null)
            return links;
        foreach (JumpRingDefinition ring in rings)
        {
            if (ring == null || ring.system == null)
                continue;
            foreach (SolarSystemDefinition to in ring.links)
            {
                if (to == null || to == ring.system || links.Exists(l => (l.a == ring.system && l.b == to) || (l.a == to && l.b == ring.system)))
                    continue;
                float distance = JumpRingDefinition.Distance(ring.system, to);
                links.Add(new GalaxyLink
                {
                    a = ring.system,
                    b = to,
                    distance = distance,
                    fuel = JumpRules.FuelCost(distance, fuelPerUnit),
                    inRange = distance <= jumpRange + 0.001f,
                });
            }
        }
        return links;
    }

    /// <summary>
    /// The route that uses the least fuel from one system to another, taking only ring links this
    /// jump range reaches. Empty (not Found) if there's no way; just the start if from == to.
    /// </summary>
    public static GalaxyRoute Find(IEnumerable<JumpRingDefinition> rings, SolarSystemDefinition from, SolarSystemDefinition to,
        float jumpRange, float fuelPerUnit)
    {
        var route = new GalaxyRoute();
        if (from == null || to == null)
            return route;

        var hops = new List<(SolarSystemDefinition from, SolarSystemDefinition to, int fuel)>();
        if (rings != null)
            foreach (JumpRingDefinition ring in rings)
                if (ring != null && ring.system != null)
                    foreach (SolarSystemDefinition next in ring.links)
                        if (next != null && JumpRingDefinition.Distance(ring.system, next) <= jumpRange + 0.001f)
                            hops.Add((ring.system, next, JumpRules.FuelCost(JumpRingDefinition.Distance(ring.system, next), fuelPerUnit)));

        var best = new Dictionary<SolarSystemDefinition, int> { [from] = 0 };
        var cameFrom = new Dictionary<SolarSystemDefinition, SolarSystemDefinition>();
        var open = new List<SolarSystemDefinition> { from };
        while (open.Count > 0)
        {
            SolarSystemDefinition here = open[0];
            foreach (SolarSystemDefinition s in open)
                if (best[s] < best[here])
                    here = s;
            open.Remove(here);
            if (here == to)
                break;
            foreach ((SolarSystemDefinition a, SolarSystemDefinition b, int fuel) in hops)
            {
                if (a != here)
                    continue;
                int cost = best[here] + fuel;
                if (best.TryGetValue(b, out int known) && known <= cost)
                    continue;
                best[b] = cost;
                cameFrom[b] = here;
                if (!open.Contains(b))
                    open.Add(b);
            }
        }

        if (!best.TryGetValue(to, out int total))
            return route;
        for (SolarSystemDefinition s = to; s != null; s = cameFrom.TryGetValue(s, out SolarSystemDefinition prev) ? prev : null)
            route.stops.Insert(0, s);
        route.fuel = total;
        return route;
    }

    /// <summary>
    /// The system a stick push picks from `from`: the closest one roughly that way on the galaxy map
    /// (within 70° of the push), or null if none is.
    /// </summary>
    public static SolarSystemDefinition Step(IEnumerable<SolarSystemDefinition> systems, SolarSystemDefinition from, Vector2 direction)
    {
        if (from == null || systems == null || direction.sqrMagnitude < 0.0001f)
            return null;
        SolarSystemDefinition pick = null;
        float pickScore = float.MaxValue;
        foreach (SolarSystemDefinition s in systems)
        {
            if (s == null || s == from)
                continue;
            Vector2 offset = s.mapPosition - from.mapPosition;
            float angle = Vector2.Angle(direction, offset);
            if (angle > 70f || offset.sqrMagnitude < 0.0001f)
                continue;
            float score = offset.magnitude * (1f + angle / 45f); // nearer, and more straight ahead, wins
            if (score < pickScore)
            {
                pickScore = score;
                pick = s;
            }
        }
        return pick;
    }
}
