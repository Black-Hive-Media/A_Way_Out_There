using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// One crew's minimap (step 16a), on its flight HUD. Draws the MinimapService's blips as icons around
/// the crew's ship: Local zoom follows the ship, System zoom shows the whole system. Tapping the map
/// button switches zoom; holding it opens a bigger system map until it's let go. Ports out of range
/// get an arrow on the edge with their distance; delivery destinations pulse. Icons update 10 times
/// a second.
/// </summary>
public class Minimap : MonoBehaviour
{
    public enum Zoom { Local, System }

    [Header("Wiring")]
    [SerializeField, Required] private Ship ship;
    [SerializeField, Required] private MinimapService minimap;
    [Tooltip("Player action for the map (D-pad up / M): tap to switch zoom, hold for the big map.")]
    [SerializeField, Required] private InputActionReference mapAction;

    [Header("Pieces")]
    [Tooltip("The map's masked area; icons are placed inside it, centred.")]
    [SerializeField, Required] private RectTransform frame;
    [SerializeField, Required] private RectTransform iconParent;
    [Tooltip("An icon (MinimapIcon), copied for each blip.")]
    [SerializeField, Required] private MinimapIcon iconTemplate;
    [Tooltip("An edge arrow (MinimapIcon with a distance label), copied for each port out of range.")]
    [SerializeField, Required] private MinimapIcon arrowTemplate;
    [Tooltip("The system's edge, drawn as an outline in System zoom.")]
    [SerializeField, Required] private RectTransform boundaryOutline;
    [Tooltip("Top line: the system you're in and its type, then the zoom.")]
    [SerializeField, Required] private TextMeshProUGUI zoomLabel;

    [Header("Feel")]
    [Tooltip("World units from the ship to the map's edge in Local zoom.")]
    [SerializeField, Min(1f)] private float localRange = 60f;
    [Tooltip("Seconds the button is held before the big map opens.")]
    [SerializeField, Min(0.05f)] private float holdSeconds = 0.35f;
    [SerializeField] private Vector2 smallSize = new Vector2(260f, 260f);
    [SerializeField] private Vector2 bigSize = new Vector2(560f, 560f);
    [Tooltip("World units to metres for arrow distances (the Hail menu uses the same).")]
    [SerializeField, Min(0.01f)] private float metresPerUnit = 10f;
    [SerializeField, Min(0f)] private float refreshSeconds = 0.1f;

    private readonly List<MapBlip> blips = new List<MapBlip>();
    private readonly List<MinimapIcon> icons = new List<MinimapIcon>();
    private readonly List<MinimapIcon> arrows = new List<MinimapIcon>();
    private Zoom zoom = Zoom.Local;
    private InputAction map;
    private float pressedAt = -1f, nextRefresh;
    private bool held, started;
    private string systemTitle = "";
    private string perk = "";

    public Zoom CurrentZoom => zoom;
    /// <summary>The big map is open (the HUD shows the minimap even in Hidden mode).</summary>
    public bool IsExpanded => held;

    private void Awake()
    {
        Wiring.Check(this);
        iconTemplate.gameObject.SetActive(false);
        arrowTemplate.gameObject.SetActive(false);
    }

    private void Start()
    {
        started = true;
        Subscribe(); // after every OnEnable, so a joining player's PlayerInput has its own actions
        ApplySize();
    }

    private void OnEnable()
    {
        if (started)
            Subscribe();
    }

    private void OnDisable()
    {
        map = null;
        held = false;
        pressedAt = -1f;
    }

    private void Subscribe() => map = PlayerActions.For(ship.Input, mapAction);

    private void Update()
    {
        ReadButton();
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + refreshSeconds;
            string title = minimap.SystemTitle(ship);
            string perkNow = minimap.PerkLabel(ship);
            if (title != systemTitle || perkNow != perk)
            {
                systemTitle = title;
                perk = perkNow;
                ApplySize();
            }
            Refresh();
        }
        Pulse();
    }

    private void ReadButton()
    {
        if (map == null || !map.enabled)
        {
            if (held)
            {
                held = false;
                ApplySize();
            }
            pressedAt = -1f;
            return;
        }
        if (map.WasPressedThisFrame())
            pressedAt = Time.unscaledTime;
        if (pressedAt >= 0f && !held && map.IsPressed() && Time.unscaledTime - pressedAt >= holdSeconds)
        {
            held = true;
            ApplySize();
            Refresh();
        }
        if (map.WasReleasedThisFrame())
        {
            if (!held && pressedAt >= 0f)
                zoom = zoom == Zoom.Local ? Zoom.System : Zoom.Local;
            held = false;
            pressedAt = -1f;
            ApplySize();
            Refresh();
        }
    }

    private void ApplySize()
    {
        frame.sizeDelta = held ? bigSize : smallSize;
        string mode = held ? "System map" : zoom == Zoom.Local ? "Local" : "System";
        string second = string.IsNullOrEmpty(perk) ? $"<alpha=#B0>{mode}" : $"<alpha=#B0>{mode} · <color=#7fe3c4>Perk: {perk}</color>";
        zoomLabel.text = string.IsNullOrEmpty(systemTitle) ? mode : $"<b>{systemTitle}</b>\n<size=80%>{second}</size>";
    }

    private bool ShowingSystem => held || zoom == Zoom.System;

    private void Refresh()
    {
        minimap.Collect(ship, blips);
        Vector2 half = frame.rect.size * 0.5f;
        Bounds bounds = minimap.SystemBounds(ship);
        Vector2 centre = ShowingSystem ? (Vector2)bounds.center : ship.Position;
        float range = ShowingSystem ? Mathf.Max(bounds.extents.x, bounds.extents.y) * 1.05f : localRange;

        boundaryOutline.gameObject.SetActive(ShowingSystem);
        if (ShowingSystem)
        {
            boundaryOutline.anchoredPosition = MinimapMath.ToMap(bounds.center, centre, range, half);
            boundaryOutline.sizeDelta = MinimapMath.ToMap((Vector2)bounds.center + (Vector2)bounds.size, centre, range, half)
                - MinimapMath.ToMap(bounds.center, centre, range, half);
        }

        int iconCount = 0, arrowCount = 0;
        // Own ship last, so it draws on top
        for (int pass = 0; pass < 2; pass++)
            foreach (MapBlip blip in blips)
            {
                if ((pass == 1) != (blip.kind == BlipKind.OwnShip))
                    continue;
                Vector2 pos = MinimapMath.ToMap(blip.position, centre, range, half);
                if (MinimapMath.Inside(pos, half, 4f))
                    Place(Take(icons, iconTemplate, iconCount++), blip, pos, blip.facing, "");
                else if (blip.ArrowWhenAway)
                {
                    Vector2 edge = MinimapMath.EdgePoint(pos, half, 12f, out float angle);
                    float metres = Vector2.Distance(blip.position, ship.Position) * metresPerUnit;
                    Place(Take(arrows, arrowTemplate, arrowCount++), blip, edge, angle - 90f, $"{metres:N0} m");
                }
            }
        Hide(icons, iconCount);
        Hide(arrows, arrowCount);
    }

    private MinimapIcon Take(List<MinimapIcon> pool, MinimapIcon template, int index)
    {
        while (pool.Count <= index)
            pool.Add(Instantiate(template, iconParent, false));
        return pool[index];
    }

    private static void Hide(List<MinimapIcon> pool, int used)
    {
        for (int i = used; i < pool.Count; i++)
            if (pool[i].gameObject.activeSelf)
                pool[i].gameObject.SetActive(false);
    }

    private void Place(MinimapIcon icon, MapBlip blip, Vector2 pos, float rotation, string distance)
    {
        if (!icon.gameObject.activeSelf)
            icon.gameObject.SetActive(true);
        icon.Show(blip, pos, rotation, distance, labelled: (blip.kind == BlipKind.Port || blip.kind == BlipKind.JumpRing) && (ShowingSystem || distance.Length > 0));
    }

    private void Pulse()
    {
        float scale = 1f + 0.3f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
        foreach (MinimapIcon icon in icons)
            if (icon.gameObject.activeSelf)
                icon.Pulse(scale);
        foreach (MinimapIcon arrow in arrows)
            if (arrow.gameObject.activeSelf)
                arrow.Pulse(scale);
    }
}
