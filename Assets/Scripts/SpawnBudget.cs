using System.Collections.Generic;

/// <summary>
/// How many floating items or asteroids each system may hold, and how fast gaps refill. A system
/// a crew visits for the first time fills straight up to the cap; after that one new object comes
/// every refill period while it's below the cap. Shared by every crew in that system.
/// </summary>
public class SpawnBudget
{
    private readonly Dictionary<string, double> nextSpawn = new Dictionary<string, double>();
    private readonly HashSet<string> filled = new HashSet<string>();

    public int MaxPerSystem { get; }
    public float RefillSeconds { get; }

    public SpawnBudget(int maxPerSystem, float refillSeconds)
    {
        MaxPerSystem = maxPerSystem;
        RefillSeconds = refillSeconds;
    }

    /// <summary>True if this system may get one more object now.</summary>
    public bool MaySpawn(string systemId, int countInSystem, double now)
    {
        if (string.IsNullOrEmpty(systemId) || countInSystem >= MaxPerSystem)
        {
            if (!string.IsNullOrEmpty(systemId) && countInSystem >= MaxPerSystem)
                filled.Add(systemId);
            return false;
        }
        if (!filled.Contains(systemId))
            return true; // first fill
        return !nextSpawn.TryGetValue(systemId, out double at) || now >= at;
    }

    /// <summary>One object was placed in this system; the next gap waits a refill period.</summary>
    public void Spawned(string systemId, double now)
    {
        if (filled.Contains(systemId))
            nextSpawn[systemId] = now + RefillSeconds;
    }
}
