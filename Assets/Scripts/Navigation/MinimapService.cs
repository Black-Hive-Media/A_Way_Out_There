using System.Collections.Generic;
using UnityEngine;

/// <summary>What a minimap draws (step 16a).</summary>
public enum BlipKind
{
    OwnShip,
    Crew,
    Npc,
    Port,
    JumpRing,
}

/// <summary>One thing on a minimap, in world space. Each view's Minimap places these as icons.</summary>
public struct MapBlip
{
    public BlipKind kind;
    public Vector2 position;
    /// <summary>Degrees, the way a ship faces (0 = the sprite's up).</summary>
    public float facing;
    public Sprite icon;
    public string label;
    public Color color;
    /// <summary>Pulses: a delivery destination, or a crew with a dock request pending.</summary>
    public bool highlight;

    /// <summary>Ports and Jump Rings get an edge arrow when they're off the map.</summary>
    public bool ArrowWhenAway => kind == BlipKind.Port || kind == BlipKind.JumpRing;
}

/// <summary>
/// Gathers what every minimap draws (step 16a): the player ships, the NPC traders in sight, and the
/// fixed MinimapMarkers (ports, later Jump Rings) that register here. One in the scene; each view's
/// Minimap asks it for blips from its own ship's point of view. Icons, not a second camera.
/// </summary>
public class MinimapService : MonoBehaviour
{
    [SerializeField, Required] private GameSession session;
    [SerializeField, Required] private NpcShipManager npcShips;
    [Tooltip("The system's edge (the MapBoundary collider). The System zoom fits it, and the map draws its outline.")]
    [SerializeField, Required] private Collider2D boundary;

    [Header("Icons")]
    [SerializeField, Required] private Sprite shipIcon;
    [SerializeField, Required] private Sprite npcIcon;
    [Tooltip("Each player's colour, by player number (player 1 first).")]
    [SerializeField] private Color[] crewColors =
    {
        new Color(0.35f, 0.8f, 1f), new Color(1f, 0.55f, 0.3f), new Color(0.55f, 1f, 0.45f), new Color(1f, 0.5f, 0.9f),
    };
    [SerializeField] private Color npcColor = new Color(0.85f, 0.85f, 0.85f);

    private readonly List<MinimapMarker> markers = new List<MinimapMarker>();
    private readonly HashSet<string> destinations = new HashSet<string>();

    /// <summary>The system's edge in world space.</summary>
    public Bounds SystemBounds => boundary.bounds;

    private void Awake() => Wiring.Check(this);

    public void Register(MinimapMarker marker)
    {
        if (marker != null && !markers.Contains(marker))
            markers.Add(marker);
    }

    public void Unregister(MinimapMarker marker) => markers.Remove(marker);

    public Color ColorOf(Ship ship)
    {
        int index = ship != null && ship.Input != null ? ship.Input.playerIndex : 0;
        return crewColors.Length > 0 ? crewColors[Mathf.Clamp(index, 0, crewColors.Length - 1)] : Color.white;
    }

    /// <summary>Fills `into` with everything `viewer`'s minimap shows (its own ship first).</summary>
    public void Collect(Ship viewer, List<MapBlip> into)
    {
        into.Clear();
        if (viewer == null)
            return;

        into.Add(ShipBlip(viewer, BlipKind.OwnShip, false));
        foreach (Ship crew in session.Ships)
            if (crew != null && crew != viewer && crew.isActiveAndEnabled)
                into.Add(ShipBlip(crew, BlipKind.Crew, DockRequestPending(viewer, crew)));

        foreach (NpcShipManager.VisibleShip npc in npcShips.VisibleShips())
            into.Add(new MapBlip
            {
                kind = BlipKind.Npc,
                position = npc.position,
                icon = npcIcon,
                label = npc.npc.name,
                color = npcColor,
            });

        destinations.Clear();
        if (session.Deliveries != null)
            foreach (DeliveryState d in session.Deliveries.Carrying(viewer.Id))
                destinations.Add(d.destinationPortId);

        foreach (MinimapMarker m in markers)
            if (m != null && m.isActiveAndEnabled)
                into.Add(new MapBlip
                {
                    kind = m.Kind,
                    position = m.transform.position,
                    icon = m.Icon,
                    label = m.Label,
                    color = m.Tint,
                    highlight = destinations.Contains(m.Id),
                });
    }

    private MapBlip ShipBlip(Ship ship, BlipKind kind, bool highlight) => new MapBlip
    {
        kind = kind,
        position = ship.Position,
        facing = ship.transform.eulerAngles.z,
        icon = shipIcon,
        label = ship.DisplayName,
        color = ColorOf(ship),
        highlight = highlight,
    };

    private bool DockRequestPending(Ship a, Ship b)
    {
        if (session.Docking == null)
            return false;
        foreach (DockingSession s in session.Docking.Sessions)
            if (s.status == DockStatus.Requested
                && ((TradeParties.Same(s.requester, a) && TradeParties.Same(s.target, b))
                    || (TradeParties.Same(s.requester, b) && TradeParties.Same(s.target, a))))
                return true;
        return false;
    }
}
