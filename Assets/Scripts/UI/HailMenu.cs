using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// The Hail menu on the flight HUD: pick a ship in this system (other crews first, then NPC traders),
/// then a quick-chat line (quick_chat.csv) or a dock request (step 12). NPCs answer on the comms panel
/// in their own personality (dialog_lines.csv) with a live market tip. The ship list also holds the
/// crew's Ship AI tone setting (step 13a). While open, the crew's input switches to the UI controls;
/// the ship keeps drifting.
/// </summary>
public class HailMenu : MonoBehaviour
{
    [Header("Wiring")]
    [SerializeField, Required] private Ship ship;
    [SerializeField, Required] private GameSession session;
    [SerializeField, Required] private NpcShipManager npcShips;
    [Tooltip("Answers dock requests for NPC traders (step 12b).")]
    [SerializeField, Required] private NpcDocking npcDocking;
    [Tooltip("The comms panel (your own lines appear there).")]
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
    private static readonly ShipAiTone[] Tones = { ShipAiTone.Helpful, ShipAiTone.Mixed, ShipAiTone.Cheeky };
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
        ship.Tone = PlayerSettingsStore.Load(session.Saves, PlayerIndex).ShipAiTone;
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
        rows.Add($"Ship AI tone: {ship.Tone}", "", null, NextTone);
        rows.Add("Close", "", null, Close);
        rows.Select(0);
    }

    private int PlayerIndex => ship.Input != null ? ship.Input.playerIndex : 0;

    /// <summary>Helpful, Mixed, Cheeky, round again; saved in the player's settings.</summary>
    private void NextTone()
    {
        ship.Tone = Tones[(System.Array.IndexOf(Tones, ship.Tone) + 1) % Tones.Length];
        PlayerSettingsStore.Update(session.Saves, PlayerIndex, s => s.shipAiTone = ship.Tone.ToString());
        ShowShips();
        rows.Select(rows.Count - 2); // stay on the tone row
        ship.Say(ship.Tone == ShipAiTone.Helpful ? DialogTriggers.ToneHelpful
            : ship.Tone == ShipAiTone.Cheeky ? DialogTriggers.ToneCheeky : DialogTriggers.ToneMixed);
    }

    private void ShowCrew(Ship other)
    {
        target = null;
        crewTarget = other;
        title.text = $"Hail {other.DisplayName}";
        rows.Clear();
        rows.Add("Ask to dock and trade", "", null, () => RequestDock(other, other.Body.linearVelocity.magnitude, other.IsFlying));
        foreach (QuickChatDefinition line in Lines())
            rows.Add(line.text, "", commsIcon, () => SendToCrew(other, line));
        rows.Add("Back", "", null, ShowShips);
        rows.Select(0);
    }

    private void SendToCrew(Ship other, QuickChatDefinition line)
    {
        Close();
        comms.Post($"You → {other.DisplayName}", line.text, DialogChannel.PlayerComms);
        other.Post(ship.DisplayName, line.text, DialogChannel.PlayerComms);
    }

    /// <summary>
    /// Asks another ship to dock. A crew must be close, slow and free to answer; an NPC trader in
    /// the Hail list can be asked from anywhere, and flies over to you (NpcDocking).
    /// </summary>
    private void RequestDock(ITradeParty other, float otherSpeed, bool otherFree)
    {
        Close();
        DockingRules rules = session.DockingRules;
        float distance = Vector2.Distance(ship.Position, other.Position);
        DockRefusal refusal = other.IsNpc ? DockRefusal.None
            : DockingService.Check(rules, distance, ship.Body.linearVelocity.magnitude, otherSpeed);
        if (refusal == DockRefusal.None && !otherFree)
            refusal = DockRefusal.Busy;
        if (refusal == DockRefusal.None)
            refusal = session.Docking.Request(ship, other, out _);

        ship.Say(refusal switch
        {
            DockRefusal.None => DialogTriggers.DockAsking,
            DockRefusal.TooFar => DialogTriggers.DockTooFar,
            DockRefusal.TooFast => DialogTriggers.DockTooFast,
            DockRefusal.Busy => DialogTriggers.DockBusy,
            _ => DialogTriggers.DockAlreadyTalking,
        }, ("other", other.DisplayName), ("distance", (rules.range * metresPerUnit).ToString("N0")));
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
        rows.Add("Ask to dock and trade", "", null, () => RequestDock(npcDocking.PartyFor(npc), 0f, true));
        foreach (NpcPassenger passenger in npc.passengers)
        {
            ListRow info = rows.Add($"Carrying {passenger.name}", $"to {session.Deliveries.PortName(passenger.destinationPortId)}", null, null);
            if (info != null)
                info.Button.interactable = false;
        }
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
        comms.Post($"You → {npc.name}", line.text, DialogChannel.PlayerComms);
        StartCoroutine(Reply(npc, line.kind));
    }

    private IEnumerator Reply(NpcTraderState npc, QuickChatDefinition.Kind kind)
    {
        yield return new WaitForSeconds(replyDelay);
        NpcTraderArchetype archetype = session.Economy.FindArchetype(npc.archetypeId);
        string personality = archetype != null ? archetype.personalityKey : "";

        ItemSpawnDefinition.Source[] sources = kind == QuickChatDefinition.Kind.AnyMining
            ? new[] { ItemSpawnDefinition.Source.AsteroidTiny, ItemSpawnDefinition.Source.AsteroidSmall, ItemSpawnDefinition.Source.AsteroidMedium, ItemSpawnDefinition.Source.AsteroidLarge }
            : new[] { ItemSpawnDefinition.Source.DebrisField };
        List<CommsTips.Tip> tips = CommsTips.Best(CommsTips.Candidates(session, ship.SystemId, sources), 3);

        DialogAsk ask = ship.Ask(SpeakerKind.Trader, personality);
        if (tips.Count == 0)
        {
            ship.Hear(ask, npc.name, DialogTriggers.NoTip);
            yield break;
        }
        CommsTips.Tip tip = tips[random.Next(tips.Count)];
        string itemName = string.IsNullOrWhiteSpace(tip.item.itemName) ? tip.item.name : tip.item.itemName;
        string portName = string.IsNullOrWhiteSpace(tip.port.displayName) ? tip.port.name : tip.port.displayName;
        ship.Hear(ask, npc.name, kind == QuickChatDefinition.Kind.AnyMining ? DialogTriggers.AnyMining : DialogTriggers.AnySalvage,
            ("item", itemName), ("port", portName), ("price", tip.price.ToString("N0")));
    }
}
