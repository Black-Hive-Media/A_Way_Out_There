using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every solar system in the scene and its Jump Rings (step 16b). Answers which system a scene
/// position is in, so each ship, asteroid and item knows its own system and crews can be in
/// different systems at once.
/// </summary>
public class Galaxy : MonoBehaviour
{
    [SerializeField, Required] private List<StarSystemRegion> regions = new List<StarSystemRegion>();
    [SerializeField, Required] private List<JumpRing> rings = new List<JumpRing>();
    [Tooltip("How far outside a system's edge still counts as that system (ships pushed past the wall).")]
    [SerializeField, Min(0f)] private float edgeMargin = 30f;

    public IReadOnlyList<StarSystemRegion> Regions => regions;
    public IReadOnlyList<JumpRing> Rings => rings;

    private void Awake() => Wiring.Check(this);

    /// <summary>The region a scene position is in; the nearest one if it's outside them all.</summary>
    public StarSystemRegion RegionAt(Vector2 world)
    {
        StarSystemRegion nearest = null;
        float best = float.MaxValue;
        foreach (StarSystemRegion r in regions)
        {
            if (r == null)
                continue;
            if (r.Contains(world, edgeMargin))
                return r;
            float d = (r.Centre - world).sqrMagnitude;
            if (d < best)
            {
                best = d;
                nearest = r;
            }
        }
        return nearest;
    }

    /// <summary>True when a scene position is inside some system's edge (where things may spawn).</summary>
    public bool Inside(Vector2 world)
    {
        StarSystemRegion region = RegionAt(world);
        return region != null && region.Inside(world);
    }

    public StarSystemRegion RegionOf(string systemId)
    {
        foreach (StarSystemRegion r in regions)
            if (r != null && r.System != null && r.System.Id == systemId)
                return r;
        return null;
    }

    /// <summary>The ring in a system that a jump from elsewhere arrives at (its first ring).</summary>
    public JumpRing ArrivalRing(SolarSystemDefinition system)
    {
        foreach (JumpRing ring in rings)
            if (ring != null && ring.Ring != null && ring.Ring.system == system)
                return ring;
        return null;
    }

    /// <summary>A content position (port, ring) in a system, as a scene position.</summary>
    public Vector2 ToWorld(SolarSystemDefinition system, Vector2 local)
    {
        StarSystemRegion region = system != null ? RegionOf(system.Id) : null;
        return region != null ? region.ToWorld(local) : local;
    }
}
