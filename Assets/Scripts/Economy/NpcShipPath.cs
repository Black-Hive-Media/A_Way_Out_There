using UnityEngine;

/// <summary>
/// Where an NPC trader's visible ship is, worked out from its timer state alone (origin, destination,
/// trip progress), so ships can appear or disappear at any moment without being simulated.
///
/// Inside one system the ship flies port to port. A trip to or from another system goes through the
/// system's jump point, matching EconomySimulation.Distance (system distance + each port's distance
/// from the system centre): the ship is seen on the leg between its port and the jump point only.
/// </summary>
public static class NpcShipPath
{
    public struct Pose
    {
        public bool visible;
        public Vector2 position;
        /// <summary>Direction of travel (normalised), or zero while parked.</summary>
        public Vector2 heading;
        /// <summary>0 at the jump point, 1 once Fade Distance away from it (always 1 for local trips).</summary>
        public float jumpFade;

        public bool Parked => heading == Vector2.zero;
    }

    /// <param name="systemId">System being shown (the player's).</param>
    /// <param name="progress">NpcTraderState.Progress(now).</param>
    /// <param name="tripDistance">EconomySimulation.Distance(origin, destination).</param>
    /// <param name="jumpPoint">Where ships enter and leave the system.</param>
    /// <param name="offset">Added to every point so ships don't stack on one spot (parking place).</param>
    /// <param name="fadeDistance">Distance from the jump point over which a ship fades in or out.</param>
    public static Pose Evaluate(SpacePortDefinition origin, SpacePortDefinition destination, float progress,
        string systemId, float tripDistance, Vector2 jumpPoint, Vector2 offset, float fadeDistance)
    {
        var pose = new Pose { jumpFade = 1f };
        if (destination == null)
            return pose;
        if (origin == null)
            origin = destination;

        bool inOrigin = SystemId(origin) == systemId;
        bool inDestination = SystemId(destination) == systemId;
        progress = Mathf.Clamp01(progress);

        Vector2 from = origin.position + offset;
        Vector2 to = destination.position + offset;
        Vector2 jump = jumpPoint + offset;

        // Parked: just spawned at a port, or arrived and waiting for the next economy tick.
        if (origin == destination || progress >= 1f)
        {
            if (!inDestination)
                return pose;
            pose.visible = true;
            pose.position = to;
            return pose;
        }

        if (inOrigin && inDestination)
            return Fly(pose, from, to, progress);

        float total = Mathf.Max(0.001f, tripDistance);
        if (inDestination)
        {
            // Arriving from another system: seen on the last leg, jump point -> port.
            float legShare = Mathf.Clamp01(destination.position.magnitude / total);
            float legStart = 1f - legShare;
            if (progress < legStart)
                return pose;
            float t = legShare <= 0f ? 1f : (progress - legStart) / legShare;
            pose = Fly(pose, jump, to, t);
        }
        else if (inOrigin)
        {
            // Leaving for another system: seen on the first leg, port -> jump point.
            float legShare = Mathf.Clamp01(origin.position.magnitude / total);
            if (progress > legShare || legShare <= 0f)
                return pose;
            pose = Fly(pose, from, jump, progress / legShare);
        }
        else
        {
            return pose; // passing between two other systems
        }

        pose.jumpFade = fadeDistance > 0f ? Mathf.Clamp01(Vector2.Distance(pose.position, jump) / fadeDistance) : 1f;
        return pose;
    }

    private static Pose Fly(Pose pose, Vector2 from, Vector2 to, float t)
    {
        pose.visible = true;
        pose.position = Vector2.Lerp(from, to, Mathf.Clamp01(t));
        Vector2 delta = to - from;
        pose.heading = delta.sqrMagnitude > 1e-6f ? delta.normalized : Vector2.zero;
        return pose;
    }

    /// <summary>A steady parking offset for an NPC (from its id), between 0.5 and 1 × radius from the port.</summary>
    public static Vector2 ParkingOffset(string npcId, float radius)
    {
        if (radius <= 0f || string.IsNullOrEmpty(npcId))
            return Vector2.zero;
        unchecked
        {
            int hash = 17;
            foreach (char c in npcId)
                hash = hash * 31 + c; // not string.GetHashCode: that can change between runs
            float angle = (hash & 0xFFFF) / 65535f * Mathf.PI * 2f;
            float distance = radius * (0.5f + ((hash >> 16) & 0xFF) / 510f);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
        }
    }

    private static string SystemId(SpacePortDefinition port) => port != null && port.system != null ? port.system.Id : "";
}
