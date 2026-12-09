using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// The Hail menu on the flight HUD: pick a ship in this system (NPC traders now, other crews from
/// step 11), then a quick-chat line (quick_chat.csv). NPCs answer on the comms panel in their own
/// personality (npc_replies.csv) with a live market tip. Docking and trading arrive in step 12.
/// While open, the crew's input switches to the UI controls; the ship keeps drifting.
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

    public bool IsOpen => isOpen;

    private void Awake() => Wiring.Check(this);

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
        if (target != null)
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
        ClearRows();
        panel.SetActive(false);
        eventSystem.SetSelectedGameObject(null);
        ship.Input.SwitchCurrentActionMap("Player");
    }

    private void ShowShips()
    {
        target = null;
        title.text = "Hail a ship";
        ClearRows();

        Vector2 here = ship.transform.position;
        List<NpcShipManager.VisibleShip> ships = npcShips.VisibleShips();
        ships.Sort((a, b) => Vector2.Distance(here, a.position).CompareTo(Vector2.Distance(here, b.position)));
        foreach (NpcShipManager.VisibleShip s in ships)
        {
            NpcTraderState npc = s.npc;
            string kind = s.archetype != null ? s.archetype.displayName : "Trader";
            float metres = Vector2.Distance(here, s.position) * metresPerUnit;
            AddRow($"{npc.name} ({kind})", $"{metres:N0} m", s.archetype != null ? s.archetype.shipSprite : null, () => ShowLines(npc));
        }
        if (ships.Count == 0)
            AddRow("No ships in range right now", "", null, Close);
        AddRow("Close", "", null, Close);
        SelectFirst();
    }

    private void ShowLines(NpcTraderState npc)
    {
        target = npc;
        title.text = $"Hail {npc.name}";
        ClearRows();

        var lines = new List<QuickChatDefinition>(session.Content.All<QuickChatDefinition>());
        lines.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.Id, b.Id));
        foreach (QuickChatDefinition line in lines)
            AddRow(line.text, "", commsIcon, () => Send(line));
        AddRow("Back", "", null, ShowShips);
        SelectFirst();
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

    // ---------------------------------------------------------------- Rows

    private void AddRow(string name, string value, Sprite icon, UnityEngine.Events.UnityAction onClick)
    {
        GameObject row = Instantiate(rowPrefab, listParent);
        if (!row.TryGetComponent(out ListRow listRow))
        {
            Debug.LogError($"[Hail] Row template '{rowPrefab.name}' has no ListRow.", this);
            return;
        }
        listRow.SetText(name, value);
        listRow.SetIcon(icon);
        listRow.Button.onClick.AddListener(onClick);
    }

    private void ClearRows()
    {
        for (int i = listParent.childCount - 1; i >= 0; i--)
        {
            Transform child = listParent.GetChild(i);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }
    }

    private void SelectFirst()
    {
        if (listParent.childCount > 0)
            eventSystem.SetSelectedGameObject(listParent.GetChild(0).gameObject);
    }
}
