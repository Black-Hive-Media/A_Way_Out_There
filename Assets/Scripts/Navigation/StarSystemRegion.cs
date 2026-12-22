using UnityEngine;

/// <summary>
/// One solar system's area of the scene (step 16b). Every system lives in GameScene, far apart: this
/// object sits at the system's centre, so a port or ring at content position p is at centre + p. Its
/// boundary collider (MapBoundary) is the system's edge.
/// </summary>
public class StarSystemRegion : MonoBehaviour
{
    [SerializeField, Required] private SolarSystemDefinition system;
    [Tooltip("The system's edge (a MapBoundary collider). The minimap's System zoom fits it.")]
    [SerializeField, Required] private Collider2D boundary;

    public SolarSystemDefinition System => system;
    public Vector2 Centre => transform.position;
    public Bounds Bounds => boundary.bounds;
    /// <summary>The edge collider (follow cameras are kept inside it).</summary>
    public Collider2D Boundary => boundary;

    private void Awake() => Wiring.Check(this);

    /// <summary>A position inside this system (content coordinates) in the scene.</summary>
    public Vector2 ToWorld(Vector2 local) => Centre + local;

    /// <summary>True when a scene position is inside the system's edge collider.</summary>
    public bool Inside(Vector2 world) => boundary.OverlapPoint(world);

    /// <summary>True when a scene position is inside the system's edge, with some room to spare.</summary>
    public bool Contains(Vector2 world, float margin)
    {
        Bounds b = boundary.bounds;
        return world.x >= b.min.x - margin && world.x <= b.max.x + margin
            && world.y >= b.min.y - margin && world.y <= b.max.y + margin;
    }
}
