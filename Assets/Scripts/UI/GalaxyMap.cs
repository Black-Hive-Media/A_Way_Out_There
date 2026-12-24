using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// One crew's galaxy map, beside the big system map while the map button is held: every system and
/// its Jump Ring links, with fuel per jump. Links the ship's Hyperdrive can't reach are greyed, and
/// systems nobody in the save has visited show as "?". The crew picks any system (right stick, or
/// 1 / 2) and sees the cheapest route there and its fuel; the pick stays after letting go, and the
/// Jump Ring on the route pulses on the minimap until they arrive.
/// </summary>
public class GalaxyMap : MonoBehaviour
{
    [Header("Wiring")]
    [SerializeField, Required] private Ship ship;
    [SerializeField, Required] private GameSession session;
    [SerializeField, Required] private Minimap minimap;
    [SerializeField, Required] private MinimapService minimapService;
    [Tooltip("Right stick: push toward a system to pick it.")]
    [SerializeField, Required] private InputActionReference lookAction;
    [Tooltip("Previous / Next (1 / 2 on the keyboard): step through the systems.")]
    [SerializeField, Required] private InputActionReference previousAction;
    [SerializeField, Required] private InputActionReference nextAction;

    [Header("Pieces")]
    [Tooltip("Shown while the map button is held.")]
    [SerializeField, Required] private GameObject panel;
    [Tooltip("Where systems and links are drawn.")]
    [SerializeField, Required] private RectTransform area;
    [Tooltip("A system's dot. Copied per system.")]
    [SerializeField, Required] private Image nodeTemplate;
    [Tooltip("A system's name, placed under its dot. Copied per system.")]
    [SerializeField, Required] private TextMeshProUGUI labelTemplate;
    [Tooltip("A link: a thin Image, stretched and turned between two systems.")]
    [SerializeField, Required] private Image lineTemplate;
    [Tooltip("Fuel cost shown on a link.")]
    [SerializeField, Required] private TextMeshProUGUI fuelTemplate;
    [SerializeField, Required] private TextMeshProUGUI infoText;

    [Header("Look")]
    [SerializeField] private Color linkColor = new Color(0.75f, 0.8f, 0.9f, 0.9f);
    [SerializeField] private Color outOfRangeColor = new Color(0.45f, 0.45f, 0.5f, 0.5f);
    [SerializeField] private Color routeColor = new Color(1f, 0.85f, 0.3f, 1f);
    [SerializeField] private Color systemColor = new Color(0.6f, 0.75f, 1f);
    [SerializeField] private Color unknownColor = new Color(0.5f, 0.5f, 0.55f);
    [SerializeField] private Color pickedColor = new Color(1f, 0.85f, 0.3f);
    [SerializeField, Min(1f)] private float lineThickness = 4f;
    [Tooltip("Where a system's name sits from its dot.")]
    [SerializeField] private Vector2 labelOffset = new Vector2(0f, -18f);
    [SerializeField, Min(0f)] private float padding = 48f;
    [SerializeField, Min(0f)] private float refreshSeconds = 0.1f;

    private readonly List<SolarSystemDefinition> systems = new List<SolarSystemDefinition>();
    private readonly List<(Image dot, TextMeshProUGUI label)> nodes = new List<(Image, TextMeshProUGUI)>();
    private readonly List<(Image line, TextMeshProUGUI fuel)> lines = new List<(Image, TextMeshProUGUI)>();
    private InputAction look, previous, next;
    private SolarSystemDefinition picked;
    private bool wasOpen, stickArmed = true, started;
    private float nextRefresh;

    private void Awake()
    {
        Wiring.Check(this);
        nodeTemplate.gameObject.SetActive(false);
        labelTemplate.gameObject.SetActive(false);
        lineTemplate.gameObject.SetActive(false);
        fuelTemplate.gameObject.SetActive(false);
        panel.SetActive(false);
    }

    private void Start()
    {
        started = true;
        Subscribe(); // after every OnEnable, so a joining player's PlayerInput has its own actions
    }

    private void OnEnable()
    {
        if (started)
            Subscribe();
    }

    private void OnDisable()
    {
        look = previous = next = null;
        wasOpen = false;
        panel.SetActive(false);
    }

    private void Subscribe()
    {
        look = PlayerActions.For(ship.Input, lookAction);
        previous = PlayerActions.For(ship.Input, previousAction);
        next = PlayerActions.For(ship.Input, nextAction);
    }

    private void Update()
    {
        bool open = minimap.IsExpanded;
        if (open != wasOpen)
        {
            wasOpen = open;
            panel.SetActive(open);
            if (open)
                Open();
        }
        if (!open)
            return;
        ReadPicks();
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + refreshSeconds;
            Refresh();
        }
    }

    private void Open()
    {
        if (systems.Count == 0)
            Build();
        picked = FindSystem(ship.MapDestinationId) ?? ship.StarSystem;
        stickArmed = false; // a stick already pushed when the map opens doesn't pick at once
        Refresh();
    }

    // ---------------------------------------------------------------- Picking

    private void ReadPicks()
    {
        SolarSystemDefinition from = picked ?? ship.StarSystem;
        SolarSystemDefinition choice = null;

        Vector2 stick = look != null && look.activeControl != null && look.activeControl.device is Gamepad ? look.ReadValue<Vector2>() : Vector2.zero;
        if (stick.magnitude < 0.3f)
            stickArmed = true;
        else if (stickArmed && stick.magnitude > 0.6f)
        {
            stickArmed = false;
            choice = GalaxyRoutes.Step(systems, from, stick);
        }

        int index = systems.IndexOf(from);
        if (systems.Count > 0 && previous != null && previous.WasPressedThisFrame())
            choice = systems[(index - 1 + systems.Count) % systems.Count];
        if (systems.Count > 0 && next != null && next.WasPressedThisFrame())
            choice = systems[(index + 1) % systems.Count];

        if (choice == null || choice == picked)
            return;
        picked = choice;
        ship.MapDestinationId = picked == ship.StarSystem ? "" : picked.Id;
        Refresh();
    }

    private SolarSystemDefinition FindSystem(string id)
    {
        foreach (SolarSystemDefinition s in systems)
            if (s.Id == id)
                return s;
        return null;
    }

    // ---------------------------------------------------------------- Drawing

    /// <summary>Makes a dot per system and a line per link, placed from their galaxy map positions.</summary>
    private void Build()
    {
        foreach (SolarSystemDefinition s in session.Content.All<SolarSystemDefinition>())
            if (s != null)
                systems.Add(s);
        systems.Sort((a, b) => a.mapPosition.x != b.mapPosition.x ? a.mapPosition.x.CompareTo(b.mapPosition.x) : a.mapPosition.y.CompareTo(b.mapPosition.y));

        foreach (GalaxyLink link in GalaxyRoutes.Links(session.Content.All<JumpRingDefinition>(), 0f, 0f))
        {
            Image line = Instantiate(lineTemplate, area, false);
            line.gameObject.SetActive(true);
            line.transform.SetAsFirstSibling(); // under the dots
            TextMeshProUGUI fuel = Instantiate(fuelTemplate, area, false);
            fuel.gameObject.SetActive(true);
            Vector2 a = ToArea(link.a.mapPosition), b = ToArea(link.b.mapPosition);
            var rt = (RectTransform)line.transform;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = a;
            rt.sizeDelta = new Vector2(Vector2.Distance(a, b), lineThickness);
            rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            ((RectTransform)fuel.transform).anchoredPosition = (a + b) * 0.5f;
            lines.Add((line, fuel));
        }

        foreach (SolarSystemDefinition s in systems)
        {
            Vector2 at = ToArea(s.mapPosition);
            Image dot = Instantiate(nodeTemplate, area, false);
            dot.gameObject.SetActive(true);
            ((RectTransform)dot.transform).anchoredPosition = at;
            TextMeshProUGUI label = Instantiate(labelTemplate, area, false);
            label.gameObject.SetActive(true);
            ((RectTransform)label.transform).anchoredPosition = at + labelOffset;
            nodes.Add((dot, label));
        }
    }

    /// <summary>A galaxy map position inside the drawing area, keeping its shape and leaving a margin.</summary>
    private Vector2 ToArea(Vector2 mapPosition)
    {
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        foreach (SolarSystemDefinition s in systems)
        {
            min = Vector2.Min(min, s.mapPosition);
            max = Vector2.Max(max, s.mapPosition);
        }
        Vector2 span = Vector2.Max(max - min, Vector2.one);
        Vector2 room = area.rect.size - 2f * padding * Vector2.one;
        float scale = Mathf.Min(room.x / span.x, room.y / span.y);
        return (mapPosition - (min + max) * 0.5f) * scale;
    }

    private void Refresh()
    {
        SolarSystemDefinition here = ship.StarSystem;
        float fuelPerUnit = session.Markets.Settings.fuelPerJumpUnit;
        GalaxyRoute route = picked != null && picked != here
            ? GalaxyRoutes.Find(session.Content.All<JumpRingDefinition>(), here, picked, ship.JumpRange, fuelPerUnit)
            : null;
        List<GalaxyLink> links = GalaxyRoutes.Links(session.Content.All<JumpRingDefinition>(), ship.JumpRange, fuelPerUnit);
        HashSet<string> wanted = WantedSystems();

        for (int i = 0; i < lines.Count && i < links.Count; i++)
        {
            GalaxyLink link = links[i];
            bool onRoute = route != null && route.Uses(link.a, link.b);
            lines[i].line.color = onRoute ? routeColor : link.inRange ? linkColor : outOfRangeColor;
            lines[i].fuel.text = link.inRange ? $"{link.fuel}" : $"{link.fuel} (too far)";
            lines[i].fuel.color = lines[i].line.color;
        }

        Color crewColor = minimapService.ColorOf(ship);
        float pulse = 1f + 0.25f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
        for (int i = 0; i < nodes.Count; i++)
        {
            SolarSystemDefinition s = systems[i];
            bool known = Known(s);
            bool isHere = s == here, isPicked = s == picked && !isHere;
            nodes[i].dot.color = isHere ? crewColor : isPicked ? pickedColor : known ? systemColor : unknownColor;
            nodes[i].dot.transform.localScale = Vector3.one * (isPicked || isHere ? 1.3f : 1f);
            string tag = isHere ? "\n<size=75%>You are here</size>" : wanted.Contains(s.Id) ? "\n<size=75%>Job here</size>" : "";
            nodes[i].label.text = (known ? NameOf(s) : "?") + tag;
        }

        infoText.text = Info(here, route);
    }

    /// <summary>Systems with a delivery destination aboard or a community goal running.</summary>
    private HashSet<string> WantedSystems()
    {
        var wanted = new HashSet<string>();
        foreach (DeliveryState d in session.Deliveries.Carrying(ship.Id))
        {
            SpacePortDefinition port = session.Deliveries.Port(d.destinationPortId);
            if (port != null && port.system != null)
                wanted.Add(port.system.Id);
        }
        foreach (GoalState g in session.Goals.Showing())
            if (g.status == GoalStatus.Active)
                wanted.Add(g.systemId);
        return wanted;
    }

    private string Info(SolarSystemDefinition here, GalaxyRoute route)
    {
        string how = "Push the right stick (or 1 / 2) to pick a system.";
        if (picked == null || picked == here)
            return $"<b>Galaxy map</b>\nYou're in {(here != null ? NameOf(here) : "deep space")}. {how}";
        string where = Known(picked) ? NameOf(picked) : "an unexplored system";
        if (route == null || !route.Found)
            return $"<b>Trip to {where}</b>\nYour Hyperdrive can't reach it yet. A better Hyperdrive jumps farther.";
        var names = new List<string>();
        foreach (SolarSystemDefinition s in route.stops)
            names.Add(Known(s) ? NameOf(s) : "?");
        string jumps = route.Jumps == 1 ? "1 jump" : $"{route.Jumps} jumps";
        string fuel = ship.Fuel + 0.001f >= route.fuel ? $"{route.fuel} fuel (you have {Mathf.FloorToInt(ship.Fuel)})"
            : $"{route.fuel} fuel, but you have {Mathf.FloorToInt(ship.Fuel)}. Refuel at a port first!";
        return $"<b>Trip to {where}</b>\n{string.Join(" > ", names)}\n{jumps}, {fuel}";
    }

    private bool Known(SolarSystemDefinition s) => s == ship.StarSystem || session.HasVisited(s.Id);

    private static string NameOf(SolarSystemDefinition s) => string.IsNullOrWhiteSpace(s.displayName) ? s.name : s.displayName;
}
