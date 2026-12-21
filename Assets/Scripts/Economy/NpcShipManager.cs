using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws NPC traders as ships while they are in the player's system (design: "An NPC becomes a
/// visible ship only in a system a player is in"). Everywhere else they stay timers in the economy
/// tick. Ships are placed from each trader's saved trip (NpcShipPath), so loading a save, pausing or
/// changing the tick never puts them out of step. One per scene, on the NpcShips object, with the
/// GameSession assigned in the Inspector.
/// </summary>
[DisallowMultipleComponent]
public class NpcShipManager : MonoBehaviour
{
    /// <summary>How visible ships look and move (shared by every NpcShipView).</summary>
    [Serializable]
    public class Look
    {
        [Tooltip("Sorting layer for the hull and name tag.")]
        public string sortingLayerName = "Default";
        [Tooltip("Below the player ship (0) so crews always draw on top.")]
        public int sortingOrder = -1;
        [Tooltip("How fast a ship turns to face its new course, in degrees per second.")]
        [Min(1f)] public float turnDegreesPerSecond = 240f;
        [Tooltip("Fade-in time when a ship first appears (a load, or arriving at a port).")]
        [Min(0f)] public float appearSeconds = 0.75f;
        public bool showNames = true;
        [Min(0.1f)] public float nameFontSize = 6f;
        [Tooltip("Height of the name tag above the ship's centre.")]
        public float nameOffset = 3.2f;
        public Color nameColor = new Color(1f, 1f, 1f, 0.85f);
    }

    [Tooltip("The scene's GameSession (economy, clock, current system).")]
    [SerializeField, Required] private GameSession session;

    [Tooltip("Where ships enter and leave this system. Trip times assume the system centre (0, 0).")]
    [SerializeField] private Vector2 jumpPoint = Vector2.zero;

    [Tooltip("Ships park up to this far from a port's position, each in its own spot.")]
    [SerializeField, Min(0f)] private float parkingRadius = 5f;

    [Tooltip("Ships fade out as they reach the jump point (and in as they leave it) over this distance.")]
    [SerializeField, Min(0f)] private float jumpFadeDistance = 6f;

    [SerializeField] private Look look = new Look();

    private readonly Dictionary<string, NpcShipView> views = new Dictionary<string, NpcShipView>();
    private readonly HashSet<string> shownThisFrame = new HashSet<string>();
    private readonly List<string> toRemove = new List<string>();
    private readonly HashSet<string> warnedNoSprite = new HashSet<string>();
    /// <summary>NPCs drawn off their route (flying over to dock, step 12b), and where their route would put them.</summary>
    private readonly Dictionary<string, Vector2> detours = new Dictionary<string, Vector2>();
    private readonly Dictionary<string, Vector2> routePositions = new Dictionary<string, Vector2>();

    /// <summary>NPC ids with a visible ship right now.</summary>
    public IReadOnlyCollection<string> VisibleNpcIds => views.Keys;

    /// <summary>A visible NPC ship: its trader, kind and where it is now.</summary>
    public struct VisibleShip
    {
        public NpcTraderState npc;
        public NpcTraderArchetype archetype;
        public Vector2 position;
    }

    /// <summary>The NPC ships drawn in this system right now (for the Hail menu).</summary>
    public List<VisibleShip> VisibleShips()
    {
        var ships = new List<VisibleShip>();
        EconomySimulation economy = session.Economy;
        if (economy == null)
            return ships;
        foreach (NpcTraderState npc in economy.State.npcs)
            if (views.TryGetValue(npc.id, out NpcShipView view) && view != null)
                ships.Add(new VisibleShip { npc = npc, archetype = economy.FindArchetype(npc.archetypeId), position = view.transform.position });
        return ships;
    }

    /// <summary>Draws this NPC here instead of on its route, until ClearDetour.</summary>
    public void SetDetour(string npcId, Vector2 position) => detours[npcId] = position;

    public void ClearDetour(string npcId) => detours.Remove(npcId);

    /// <summary>Where this NPC's route would put it now (also while it's on a detour).</summary>
    public bool TryGetRoutePosition(string npcId, out Vector2 position) => routePositions.TryGetValue(npcId, out position);

    /// <summary>Where this NPC's ship is drawn now; false if it isn't visible in this system.</summary>
    public bool TryGetPosition(string npcId, out Vector2 position)
    {
        bool shown = views.TryGetValue(npcId, out NpcShipView view) && view != null;
        position = shown ? (Vector2)view.transform.position : Vector2.zero;
        return shown;
    }

    private void Awake() => Wiring.Check(this);

    private void LateUpdate()
    {
        EconomySimulation economy = session.Economy;
        shownThisFrame.Clear();

        if (economy != null)
        {
            string systemId = session.CurrentSystemId;
            double now = session.Clock.Now;
            foreach (NpcTraderState npc in economy.State.npcs)
                ShowIfHere(economy, npc, systemId, now);
        }

        toRemove.Clear();
        foreach (KeyValuePair<string, NpcShipView> pair in views)
            if (!shownThisFrame.Contains(pair.Key))
                toRemove.Add(pair.Key);
        foreach (string id in toRemove)
        {
            routePositions.Remove(id);
            if (views[id] != null)
                Destroy(views[id].gameObject);
            views.Remove(id);
        }
    }

    private void ShowIfHere(EconomySimulation economy, NpcTraderState npc, string systemId, double now)
    {
        SpacePortDefinition origin = economy.FindPort(npc.originPortId);
        SpacePortDefinition destination = economy.FindPort(npc.destinationPortId);
        NpcTraderArchetype archetype = economy.FindArchetype(npc.archetypeId);
        if (destination == null || archetype == null)
            return;

        NpcShipPath.Pose pose = NpcShipPath.Evaluate(origin, destination, npc.Progress(now), systemId,
            economy.Distance(origin, destination), jumpPoint, NpcShipPath.ParkingOffset(npc.id, parkingRadius), jumpFadeDistance);
        routePositions[npc.id] = pose.position;
        if (detours.TryGetValue(npc.id, out Vector2 detour))
        {
            Vector2 from = views.TryGetValue(npc.id, out NpcShipView shown) && shown != null ? (Vector2)shown.transform.position : detour;
            Vector2 move = detour - from;
            pose.heading = move.sqrMagnitude > 1e-4f ? move.normalized : Vector2.zero;
            pose.position = detour;
            pose.visible = true;
            pose.jumpFade = 1f;
        }
        if (!pose.visible)
            return;

        if (archetype.shipSprite == null)
        {
            if (warnedNoSprite.Add(archetype.Id))
                Debug.LogWarning($"[NpcShips] {archetype.Id} has no Ship Sprite, so its traders aren't drawn. Set ship_sprite in npc_archetypes.csv and re-import.", archetype);
            return;
        }

        if (!views.TryGetValue(npc.id, out NpcShipView view) || view == null)
        {
            view = NpcShipView.Create(transform, npc.id, look);
            views[npc.id] = view;
        }
        view.Show(archetype, npc.name, pose, look, Time.deltaTime);
        shownThisFrame.Add(npc.id);
    }
}
