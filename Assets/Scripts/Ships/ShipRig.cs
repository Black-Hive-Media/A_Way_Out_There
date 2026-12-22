using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Everything one crew needs on screen (step 11a): their ship, view camera, follow camera, flight
/// HUD and dock menu. One per ship slot in the scene; slots 2-4 stay hidden until a player joins
/// (CrewJoin). Ports reach a docked ship's camera and dock menu through Ship.Rig.
/// </summary>
public class ShipRig : MonoBehaviour
{
    [SerializeField, Required] private Ship ship;
    [Tooltip("The camera that draws this crew's split-screen view.")]
    [SerializeField, Required] private Camera viewCamera;
    [Tooltip("The Cinemachine camera that follows the ship (its own output channel).")]
    [SerializeField, Required] private CinemachineCamera followCamera;
    [SerializeField, Required] private SpacePortUI dockMenu;
    [SerializeField, Required] private HudModes hud;
    [Tooltip("The dock menu's own camera (shown instead of the view camera while docked).")]
    [SerializeField, Required] private Camera dockCamera;
    [Tooltip("This ship's Co-pilot seat (hidden until someone takes it).")]
    [SerializeField, Required] private CoPilotSeat coPilot;
    [Tooltip("The reply list on this crew's comms panel (step 13b).")]
    [SerializeField, Required] private CommsReplies replies;
    [Tooltip("Keeps the follow camera inside the edge of the system the ship is in (step 16b).")]
    [SerializeField, Required] private CinemachineConfiner2D confiner;

    public Ship Ship => ship;
    public CinemachineCamera FollowCamera => followCamera;
    public SpacePortUI DockMenu => dockMenu;
    public CoPilotSeat CoPilot => coPilot;
    public CommsReplies Replies => replies;

    /// <summary>True once a player has this ship (its slot is showing).</summary>
    public bool Joined => gameObject.activeSelf;

    private void Awake() => Wiring.Check(this);

    /// <summary>After a jump or a load the ship can be in another system: move the camera's edge with it.</summary>
    private void LateUpdate()
    {
        GameSession session = ship.Session;
        StarSystemRegion region = session != null && session.Galaxy != null ? session.Galaxy.RegionAt(ship.Position) : null;
        if (region == null || confiner.BoundingShape2D == region.Boundary)
            return;
        confiner.BoundingShape2D = region.Boundary;
        confiner.InvalidateBoundingShapeCache();
    }

    /// <summary>Puts this crew's view (flying and docked) in its part of the screen.</summary>
    public void SetView(Rect rect, bool quarter)
    {
        viewCamera.rect = rect;
        dockCamera.rect = rect;
        hud.QuarterScreen = quarter;
    }
}
