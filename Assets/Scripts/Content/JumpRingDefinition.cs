using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A Jump Ring (step 16b): a fixed gate in one system with links to other systems. A link's jump
/// distance is the map distance between the two systems; a ship takes it only if its Hyperdrive's
/// jump_range reaches, and pays fuel for it. Imported from jump_rings.csv.
/// </summary>
[CreateAssetMenu(fileName = "ring_new", menuName = "Content/Jump Ring")]
public class JumpRingDefinition : ContentDefinition
{
    public SolarSystemDefinition system;
    public string displayName;

    [Tooltip("Position of the ring inside its system (like a port's position).")]
    public Vector2 position;

    [Tooltip("Systems this ring jumps to. The ship arrives at the destination system's ring.")]
    public List<SolarSystemDefinition> links = new List<SolarSystemDefinition>();

    /// <summary>Jump distance between two systems: their galaxy map distance.</summary>
    public static float Distance(SolarSystemDefinition from, SolarSystemDefinition to) =>
        from != null && to != null ? Vector2.Distance(from.mapPosition, to.mapPosition) : 0f;
}
