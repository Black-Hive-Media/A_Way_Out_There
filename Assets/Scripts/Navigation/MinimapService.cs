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
    /// <summary>Pulses: a delivery destination, a community goal drop-off port, the Jump Ring on the crew's planned route, or a crew with a dock request pending.</summary>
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
    [Tooltip("Home system's edge, used when a ship is outside every system's area. Each system's own edge comes from the Galaxy.")]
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

    [SerializeField] private Color ringOutOfRangeColor = new Color(0.55f, 0.55f, 0.6f);

    /// <summary>The edge of the system this ship is in, in world space.</summary>
    public Bounds SystemBounds(Ship viewer)
    {
        StarSystemRegion region = viewer != null ? session.Galaxy.RegionAt(viewer.Position) : null;
        return region != null ? region.Bounds : boundary.bounds;
    }

    /// <summary>"Sol System · Refinery": where this ship is and what kind of system it is.</summary>
    public string SystemTitle(Ship viewer) => session.SystemTitle(viewer != null ? viewer.StarSystem : null);

    /// <summary>The community goal perk running in the viewer's system ("20% off fuel"), or "".</summary>
    public string PerkLabel(Ship viewer) => session.PerkLabel(viewer != null ? viewer.StarSystem : null);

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

        // Only what's in the viewer's own system (step 16b)
        StarSystemRegion here = session.Galaxy.RegionAt(viewer.Position);
        bool Here(Vector2 p) => here == null || session.Galaxy.RegionAt(p) == here;

        into.Add(ShipBlip(viewer, BlipKind.OwnShip, false));
        foreach (Ship crew in session.Ships)
            if (crew != null && crew != viewer && crew.isActiveAndEnabled && Here(crew.Position))
                into.Add(ShipBlip(crew, BlipKind.Crew, DockRequestPending(viewer, crew)));

        foreach (NpcShipManager.VisibleShip npc in npcShips.VisibleShips())
            if (Here(npc.position))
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
        if (session.Goals != null)
            foreach (GoalState g in session.Goals.Showing())
                if (g.status == GoalStatus.Active && session.Goals.Template(g) is GoalTemplateDefinition t)
                    foreach (SpacePortDefinition port in t.dropoffPorts)
                        if (port != null)
                            destinations.Add(port.Id);

        // The ring that starts the trip picked on the galaxy map pulses too
        SolarSystemDefinition nextStop = session.PlannedRoute(viewer)?.NextStop;

        foreach (MinimapMarker m in markers)
            if (m != null && m.isActiveAndEnabled && Here(m.transform.position))
                into.Add(new MapBlip
                {
                    kind = m.Kind,
                    position = m.transform.position,
                    icon = m.Icon,
                    label = m.Label,
                    color = m.Ring != null && !AnyLinkInRange(m.Ring, viewer) ? ringOutOfRangeColor : m.Tint,
                    highlight = destinations.Contains(m.Id) || (nextStop != null && m.Ring != null && m.Ring.Ring.links.Contains(nextStop)),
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

    /// <summary>Greyed out when the ship's Hyperdrive can't reach any of the ring's links.</summary>
    private static bool AnyLinkInRange(JumpRing ring, Ship viewer)
    {
        foreach (SolarSystemDefinition to in ring.Ring.links)
            if (to != null && JumpRingDefinition.Distance(ring.Ring.system, to) <= viewer.JumpRange + 0.001f)
                return true;
        return false;
    }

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
