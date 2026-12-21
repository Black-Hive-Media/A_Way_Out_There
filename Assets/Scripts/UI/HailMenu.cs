using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// The Hail menu on the flight HUD: pick a ship in this system (other crews first, then NPC traders),
/// then a quick-chat line (quick_chat.csv) or, for a crew, a dock request (step 12). NPCs answer on
/// the comms panel in their own personality (npc_replies.csv) with a live market tip; NPC docking
/// arrives in step 12b. While open, the crew's input switches to the UI controls; the ship keeps drifting.
/// </summary>
public class HailMenu : MonoBehaviour
{
    [Header("Wiring")]
    [SerializeField, Required] private Ship ship;
    [SerializeField, Required] private GameSession session;
    [SerializeField, Required] private NpcShipManager npcShips;
    [Tooltip("The comms panel's voice (replies and your lines appear there).")]
    [SerializeField, Required] private AI_Manager comms;
    [SerializeField, Required] private EventSystem eventSystem;
    [Tooltip("Player action that opens the menu (Y / H).")]
    [SerializeField, Required] private InputActionReference hailAction;
    [Tooltip("UI action that goes back or closes (B / Esc).")]
    [SerializeField, Required] private InputActionReference cancelAction;

    [Header("Menu")]
    [SerializeField, Required] private GameObject panel;
    [SerializeField, Required] private TextMeshProUGUI title;
    [SerializeField, Required] private Transform listParent;
    [Tooltip("Row template with a ListRow (the dock menu's PortRow).")]
    [SerializeField, Required] private GameObject rowPrefab;
    [SerializeField] private Sprite commsIcon;

    [Header("Feel")]
    [Tooltip("Seconds before an NPC answers.")]
    [SerializeField, Min(0)] private float replyDelay = 1.5f;
    [Tooltip("World units to metres for the distance shown.")]
    [SerializeField, Min(0.01f)] private float metresPerUnit = 10f;

    private readonly System.Random random = new System.Random();
    private bool isOpen;
    private NpcTraderState target;
    private Ship crewTarget;
    private RowList rows;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        if (Wiring.Check(this))
            rows = new RowList(listParent, rowPrefab, eventSystem);
    }

    private InputAction hail, cancel;

    private bool started;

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

    private void Subscribe()
    {
        if (hail != null) hail.performed -= OnHail;
        if (cancel != null) cancel.performed -= OnCancel;
        hail = PlayerActions.For(ship != null ? ship.Input : null, hailAction);
        cancel = PlayerActions.For(ship != null ? ship.Input : null, cancelAction);
        if (hail != null) hail.performed += OnHail;
        if (cancel != null) cancel.performed += OnCancel;
    }

    private void OnDisable()
    {
        if (hail != null) hail.performed -= OnHail;
        if (cancel != null) cancel.performed -= OnCancel;
        if (isOpen)
        {
            // Hidden (docking): just close; the port owns the controls now
            isOpen = false;
            target = null;
            crewTarget = null;
            panel.SetActive(false);
        }
    }

    private void OnHail(InputAction.CallbackContext _)
    {
        if (!isOpen)
            Open();
    }

    private void OnCancel(InputAction.CallbackContext _)
    {
        if (!isOpen)
            return;
        if (target != null || crewTarget != null)
            ShowShips();
        else
            Close();
    }

    /// <summary>Opens the menu on the list of ships. Hook the comms panel's Hail button here.</summary>
    public void Open()
    {
        if (!isActiveAndEnabled || isOpen)
            return;
        isOpen = true;
        panel.SetActive(true);
        ship.Input.SwitchCurrentActionMap("UI");
        ShowShips();
    }

    public void Close()
    {
        if (!isOpen)
            return;
        isOpen = false;
        target = null;
        crewTarget = null;
        rows.Clear();
        panel.SetActive(false);
        eventSystem.SetSelectedGameObject(null);
        ship.Input.SwitchCurrentActionMap("Player");
    }

    private void ShowShips()
    {
        target = null;
        crewTarget = null;
        title.text = "Hail a ship";
        rows.Clear();

        Vector2 here = ship.transform.position;
        foreach (Ship crew in session.Ships)
        {
            if (crew == null || crew == ship || !crew.isActiveAndEnabled)
                continue;
            Ship other = crew;
            float crewMetres = Vector2.Distance(here, other.transform.position) * metresPerUnit;
            rows.Add($"{other.DisplayName} (crew)", $"{crewMetres:N0} m", other.HullRenderer != null ? other.HullRenderer.sprite : null, () => ShowCrew(other));
        }
        List<NpcShipManager.VisibleShip> ships = npcShips.VisibleShips();
        ships.Sort((a, b) => Vector2.Distance(here, a.position).CompareTo(Vector2.Distance(here, b.position)));
        foreach (NpcShipManager.VisibleShip s in ships)
        {
            NpcTraderState npc = s.npc;
            string kind = s.archetype != null ? s.archetype.displayName : "Trader";
            float metres = Vector2.Distance(here, s.position) * metresPerUnit;
            rows.Add($"{npc.name} ({kind})", $"{metres:N0} m", s.archetype != null ? s.archetype.shipSprite : null, () => ShowLines(npc));
        }
        if (rows.Count == 0)
            rows.Add("No ships in range right now", "", null, Close);
        rows.Add("Close", "", null, Close);
        rows.Select(0);
    }

    private void ShowCrew(Ship other)
    {
        target = null;
        crewTarget = other;
        title.text = $"Hail {other.DisplayName}";
        rows.Clear();
        rows.Add("Ask to dock and trade", "", null, () => RequestDock(other));
        foreach (QuickChatDefinition line in Lines())
            rows.Add(line.text, "", commsIcon, () => SendToCrew(other, line));
        rows.Add("Back", "", null, ShowShips);
        rows.Select(0);
    }

    private void SendToCrew(Ship other, QuickChatDefinition line)
    {
        Close();
        comms.Post($"You → {other.DisplayName}", line.text);
        other.Post(ship.DisplayName, line.text);
    }

    /// <summary>Asks another crew to dock, if both ships are close and slow and they're free to answer.</summary>
    private void RequestDock(Ship other)
    {
        Close();
        DockingRules rules = session.DockingRules;
        float distance = Vector2.Distance(ship.transform.position, other.transform.position);
        DockRefusal refusal = DockingService.Check(rules, distance, ship.Body.linearVelocity.magnitude, other.Body.linearVelocity.magnitude);
        if (refusal == DockRefusal.None && !other.IsFlying)
            refusal = DockRefusal.Busy;
        if (refusal == DockRefusal.None)
            refusal = session.Docking.Request(ship, other, out _);

        string name = other.DisplayName;
        comms.Post("Ship AI", refusal switch
        {
            DockRefusal.None => $"Asking {name} to dock...",
            DockRefusal.TooFar => $"Get within {rules.range * metresPerUnit:N0} m of {name} to dock.",
            DockRefusal.TooFast => "Slow down first! Both ships need to be nearly still to dock.",
            DockRefusal.Busy => $"{name} is busy right now. Try again in a moment.",
            _ => $"{name} is already talking to another ship.",
        });
    }

    /// <summary>Quick-chat lines in menu order. withTips: only the lines NPCs answer with a tip.</summary>
    private List<QuickChatDefinition> Lines(bool withTips = false)
    {
        var lines = new List<QuickChatDefinition>();
        foreach (QuickChatDefinition line in session.Content.All<QuickChatDefinition>())
            if (!withTips || line.kind != QuickChatDefinition.Kind.Chat)
                lines.Add(line);
        lines.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.Id, b.Id));
        return lines;
    }

    private void ShowLines(NpcTraderState npc)
    {
        target = npc;
        crewTarget = null;
        title.text = $"Hail {npc.name}";
        rows.Clear();
        foreach (QuickChatDefinition line in Lines(withTips: true))
            rows.Add(line.text, "", commsIcon, () => Send(line));
        rows.Add("Back", "", null, ShowShips);
        rows.Select(0);
    }

    private void Send(QuickChatDefinition line)
    {
        NpcTraderState npc = target;
        if (npc == null)
            return;
        Close();
        comms.Post($"You → {npc.name}", line.text);
        StartCoroutine(Reply(npc, line.kind));
    }

    private IEnumerator Reply(NpcTraderState npc, QuickChatDefinition.Kind kind)
    {
        yield return new WaitForSeconds(replyDelay);
        NpcTraderArchetype archetype = session.Economy.FindArchetype(npc.archetypeId);
        string personality = archetype != null ? archetype.personalityKey : NpcReplyDefinition.DefaultPersonality;

        ItemSpawnDefinition.Source[] sources = kind == QuickChatDefinition.Kind.AnyMining
            ? new[] { ItemSpawnDefinition.Source.AsteroidTiny, ItemSpawnDefinition.Source.AsteroidSmall, ItemSpawnDefinition.Source.AsteroidMedium, ItemSpawnDefinition.Source.AsteroidLarge }
            : new[] { ItemSpawnDefinition.Source.DebrisField };
        List<CommsTips.Tip> tips = CommsTips.Best(CommsTips.Candidates(session, sources), 3);

        NpcReplyDefinition.Kind replyKind = tips.Count == 0 ? NpcReplyDefinition.Kind.NoTip
            : kind == QuickChatDefinition.Kind.AnyMining ? NpcReplyDefinition.Kind.AnyMining : NpcReplyDefinition.Kind.AnySalvage;
        NpcReplyDefinition reply = FindReply(personality, replyKind);
        if (reply == null)
            yield break;

        string text = "";
        if (tips.Count > 0)
        {
            CommsTips.Tip tip = tips[random.Next(tips.Count)];
            string itemName = string.IsNullOrWhiteSpace(tip.item.itemName) ? tip.item.name : tip.item.itemName;
            string portName = string.IsNullOrWhiteSpace(tip.port.displayName) ? tip.port.name : tip.port.displayName;
            text = reply.Pick(random, itemName, portName, tip.price);
        }
        else
            text = reply.Pick(random, "", "", 0);
        comms.Post(npc.name, text);
    }

    /// <summary>The personality's reply for this kind, else the default personality's.</summary>
    private NpcReplyDefinition FindReply(string personality, NpcReplyDefinition.Kind kind)
    {
        NpcReplyDefinition fallback = null;
        foreach (NpcReplyDefinition r in session.Content.All<NpcReplyDefinition>())
        {
            if (r.kind != kind)
                continue;
            if (r.personalityKey == personality)
                return r;
            if (r.personalityKey == NpcReplyDefinition.DefaultPersonality)
                fallback = r;
        }
        return fallback;
    }
}
