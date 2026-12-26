using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// One crew's Codex screen, opened and closed with the Codex button (View, or C) while flying. It
/// shows every item and variant in a grid: found pages with their icon, the rest as dark
/// silhouettes. The picked page (right stick, or Previous / Next) shows who found it first, where
/// and when, or a hint where to look. The game keeps running (local co-op), so the ship still flies.
/// </summary>
public class CodexScreen : MonoBehaviour
{
    [Header("Wiring")]
    [SerializeField, Required] private Ship ship;
    [SerializeField, Required] private GameSession session;
    [Tooltip("Opens and closes the Codex (View on a gamepad, C on the keyboard).")]
    [SerializeField, Required] private InputActionReference codexAction;
    [Tooltip("Right stick: move the pick around the grid.")]
    [SerializeField, Required] private InputActionReference lookAction;
    [Tooltip("Previous / Next (1 / 2 on the keyboard): step through the pages.")]
    [SerializeField, Required] private InputActionReference previousAction;
    [SerializeField, Required] private InputActionReference nextAction;

    [Header("Pieces")]
    [Tooltip("Shown while the Codex is open.")]
    [SerializeField, Required] private GameObject panel;
    [Tooltip("Holds the page tiles (a GridLayoutGroup).")]
    [SerializeField, Required] private GridLayoutGroup grid;
    [Tooltip("A page tile. Copied per page.")]
    [SerializeField, Required] private CodexCard cardTemplate;
    [Tooltip("\"Codex · 9 / 26 found\".")]
    [SerializeField, Required] private TextMeshProUGUI titleText;
    [Tooltip("The picked page: name, category, first find or hint.")]
    [SerializeField, Required] private TextMeshProUGUI detailsText;

    [Header("Look")]
    [SerializeField, Min(1)] private int columns = 7;
    [SerializeField] private Color foundColour = new Color(0.16f, 0.22f, 0.34f, 0.95f);
    [SerializeField] private Color unfoundColour = new Color(0.1f, 0.11f, 0.15f, 0.9f);
    [SerializeField] private Color pickedColour = new Color(0.85f, 0.65f, 0.2f, 1f);
    [SerializeField, Min(0f)] private float refreshSeconds = 0.5f;

    private readonly List<CodexCard> cards = new List<CodexCard>();
    private List<CodexSlot> slots = new List<CodexSlot>();
    private InputAction toggle, look, previous, next;
    private int picked, foundCount = -1;
    private bool open, stickArmed = true, started;
    private float nextRefresh;

    public bool IsOpen => open;

    private void Awake()
    {
        Wiring.Check(this);
        cardTemplate.gameObject.SetActive(false);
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
        if (toggle != null)
            toggle.performed -= OnToggle;
        toggle = look = previous = next = null;
        SetOpen(false);
    }

    private void Subscribe()
    {
        if (toggle != null)
            toggle.performed -= OnToggle;
        toggle = PlayerActions.For(ship.Input, codexAction);
        look = PlayerActions.For(ship.Input, lookAction);
        previous = PlayerActions.For(ship.Input, previousAction);
        next = PlayerActions.For(ship.Input, nextAction);
        if (toggle != null)
            toggle.performed += OnToggle;
    }

    private void OnToggle(InputAction.CallbackContext _) => SetOpen(!open);

    private void SetOpen(bool value)
    {
        open = value;
        panel.SetActive(value);
        if (!value)
            return;
        stickArmed = false; // a stick already pushed when it opens doesn't move the pick at once
        Rebuild();
    }

    private void Update()
    {
        if (!open)
            return;
        if (ship.Input != null && ship.Input.currentActionMap != null && ship.Input.currentActionMap.name != "Player")
        {
            SetOpen(false); // docked or in a menu: the port menu takes over
            return;
        }
        ReadPicks();
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + refreshSeconds;
            if (session.Universe.codex.Count != foundCount)
                Rebuild(); // someone found something while it was open
        }
    }

    private void ReadPicks()
    {
        int step = 0;
        if (previous != null && previous.WasPressedThisFrame()) step = -1;
        if (next != null && next.WasPressedThisFrame()) step = 1;

        Vector2 stick = look != null && look.activeControl != null && look.activeControl.device is Gamepad ? look.ReadValue<Vector2>() : Vector2.zero;
        if (stick.magnitude < 0.3f)
            stickArmed = true;
        else if (stickArmed && stick.magnitude > 0.6f)
        {
            stickArmed = false;
            step = Mathf.Abs(stick.x) >= Mathf.Abs(stick.y) ? (stick.x > 0 ? 1 : -1) : (stick.y > 0 ? -columns : columns);
        }
        if (step == 0 || slots.Count == 0)
            return;
        int target = picked + step;
        if (Mathf.Abs(step) == 1)
            target = (target + slots.Count) % slots.Count;
        else if (target < 0 || target >= slots.Count)
            return; // up or down past the edge stays put
        Pick(target);
    }

    private void Rebuild()
    {
        ContentDatabase content = session.Content;
        List<string> order = content.All<ItemCategoryDefinition>().Where(c => c != null).Select(c => c.Id).ToList();
        slots = CodexBook.Slots(content.All<CollectibleItem>(), content.All<ItemVariantDefinition>(), order, session.Universe.codex);
        foundCount = session.Universe.codex.Count;

        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = columns;
        while (cards.Count < slots.Count)
        {
            CodexCard card = Instantiate(cardTemplate, grid.transform);
            card.gameObject.SetActive(true);
            cards.Add(card);
        }
        for (int i = 0; i < cards.Count; i++)
        {
            cards[i].gameObject.SetActive(i < slots.Count);
            if (i < slots.Count)
                cards[i].Show(slots[i], slots[i].IsFound ? foundColour : unfoundColour);
        }
        int found = slots.Count(s => s.IsFound);
        titleText.text = $"<b>Codex</b>  <alpha=#B0>{found} / {slots.Count} found";
        Pick(Mathf.Clamp(picked, 0, Mathf.Max(0, slots.Count - 1)));
    }

    private void Pick(int index)
    {
        if (picked >= 0 && picked < slots.Count && picked < cards.Count)
            cards[picked].SetColour(slots[picked].IsFound ? foundColour : unfoundColour);
        picked = index;
        if (picked < 0 || picked >= slots.Count)
        {
            detailsText.text = "";
            return;
        }
        cards[picked].SetColour(pickedColour);
        detailsText.text = Details(slots[picked]);
    }

    private string Details(CodexSlot slot)
    {
        ContentDatabase content = session.Content;
        string category = content.TryGet(slot.item.CategoryId, out ItemCategoryDefinition c) && !string.IsNullOrEmpty(c.displayName) ? c.displayName : "";
        string heading = $"<b>{(slot.IsFound ? slot.Name : "???")}</b>{(category.Length > 0 ? $"  <alpha=#B0>{category}</alpha>" : "")}";
        if (!slot.IsFound)
            return $"{heading}\n<color=#9fd3ff>Hint:</color> {CodexBook.Hint(slot, content.All<ItemSpawnDefinition>(), content.All<CollectibleItem>())}";

        string who = "a crew";
        foreach (Ship s in session.Ships)
            if (s != null && s.Id == slot.found.firstFoundByShipId)
                who = s == ship ? $"you ({s.DisplayName})" : s.DisplayName;
        string where = content.TryGet(slot.found.systemId, out SolarSystemDefinition system) ? $" in the {CodexBook.ShortName(system)} system" : "";
        string about = !string.IsNullOrWhiteSpace(slot.item.description) ? $"\n<alpha=#C0>{slot.item.description}" : "";
        return $"{heading}\nFirst found by {who}{where}, {CodexBook.When(slot.found.firstFoundAt)}.{about}";
    }
}
