using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Ship-to-ship docking on one crew's flight HUD (step 12). Answers dock requests, then, while
/// docked, sells, buys and gives items and credits through offers the other Pilot (or NPC trader,
/// answered by NpcDocking) accepts or declines. Docked ships hold still with the crew's input on the UI controls. The rules live in
/// DockingService; this only shows them.
/// </summary>
public class TradeMenu : MonoBehaviour
{
    private enum Page { Closed, Request, Docked, Pick, Waiting, Incoming }

    [Header("Wiring")]
    [SerializeField, Required] private Ship ship;
    [SerializeField, Required] private GameSession session;
    [SerializeField, Required] private EventSystem eventSystem;
    [Tooltip("UI action that goes back or says no (B / Esc).")]
    [SerializeField, Required] private InputActionReference cancelAction;
    [Tooltip("UI action that moves the selection; left and right change the price.")]
    [SerializeField, Required] private InputActionReference navigateAction;
    [Tooltip("Gives NPC traders' set prices (step 12b).")]
    [SerializeField, Required] private NpcDocking npcDocking;

    [Header("Menu")]
    [SerializeField, Required] private GameObject panel;
    [SerializeField, Required] private TextMeshProUGUI title;
    [SerializeField, Required] private Transform listParent;
    [Tooltip("Row template with a ListRow (the dock menu's PortRow).")]
    [SerializeField, Required] private GameObject rowPrefab;
    [SerializeField] private Sprite commsIcon;

    [Header("Feel")]
    [Tooltip("Seconds a dock request waits for an answer.")]
    [SerializeField, Min(1f)] private float requestTimeout = 20f;
    [SerializeField] private string chosenMark = "[x] ";

    private InputAction cancel, navigate;
    private bool started;
    private RowList rows;
    private Page page;
    private DockingSession dock;
    private TradeOffer incoming;
    private OfferKind picking;
    private readonly List<string> chosen = new List<string>();
    private int price;
    private bool priceTouched;
    private ListRow priceRow;
    private float askedAt;
    private int heldDirection;
    private float repeatAt;

    public bool IsOpen => page != Page.Closed;

    private DockingService Docking => session.Docking;
    private ITradeParty Other => dock != null ? dock.Other(ship) : null;
    /// <summary>Selling to or buying from an NPC: it names its price, which can't be changed.</summary>
    private bool FixedPrice => dock != null && dock.Npc != null && picking != OfferKind.Gift;

    private void Awake()
    {
        if (Wiring.Check(this))
            rows = new RowList(listParent, rowPrefab, eventSystem);
        panel.SetActive(false);
    }

    private void Start()
    {
        started = true;
        Subscribe(); // after GameSession.Awake made the service, and after PlayerInput copied its actions
    }

    private void OnEnable()
    {
        if (started)
            Subscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
        if (dock != null)
            Docking.End(dock);
        Hide();
    }

    private void Subscribe()
    {
        Unsubscribe();
        cancel = PlayerActions.For(ship.Input, cancelAction);
        navigate = PlayerActions.For(ship.Input, navigateAction);
        if (cancel != null) cancel.performed += OnCancel;
        Docking.Requested += OnRequested;
        Docking.Changed += OnChanged;
        Docking.OfferMade += OnOfferMade;
        Docking.OfferAnswered += OnOfferAnswered;
        Docking.Chatted += OnChatted;
    }

    private void Unsubscribe()
    {
        if (cancel != null) cancel.performed -= OnCancel;
        if (session.Docking == null)
            return;
        Docking.Requested -= OnRequested;
        Docking.Changed -= OnChanged;
        Docking.OfferMade -= OnOfferMade;
        Docking.OfferAnswered -= OnOfferAnswered;
        Docking.Chatted -= OnChatted;
    }

    // ---------------------------------------------------------------- Service events

    private void OnRequested(DockingSession s)
    {
        if (TradeParties.Same(s.target, ship))
        {
            dock = s;
            ShowRequest();
        }
        else if (TradeParties.Same(s.requester, ship))
        {
            dock = s;
            askedAt = Time.time;
        }
    }

    private void OnChanged(DockingSession s)
    {
        if (!s.Has(ship))
            return;
        ITradeParty other = s.Other(ship);
        switch (s.status)
        {
            case DockStatus.Active:
                dock = s;
                HoldStill();
                Say($"Docked with {other.DisplayName}. Happy trading!");
                ShowDocked();
                break;
            case DockStatus.Declined:
                if (TradeParties.Same(s.requester, ship))
                    Say($"{other.DisplayName} said no thanks. Maybe later!");
                dock = null;
                Hide();
                break;
            case DockStatus.Ended:
                if (page != Page.Closed && page != Page.Request)
                    Say($"Undocked from {other.DisplayName}. Safe flying!");
                dock = null;
                Hide();
                break;
        }
    }

    private void OnOfferMade(TradeOffer offer)
    {
        if (TradeParties.Same(offer.to, ship))
        {
            incoming = offer;
            ShowIncoming();
        }
        else if (TradeParties.Same(offer.from, ship))
            ShowWaiting(offer);
    }

    private void OnOfferAnswered(TradeOffer offer, TradeResult result)
    {
        if (TradeParties.Same(offer.from, ship))
        {
            if (offer.status != OfferStatus.Cancelled)
                Say(ResultLine(offer, result, proposer: true));
            if (page == Page.Waiting)
                ShowDocked();
        }
        else if (TradeParties.Same(offer.to, ship) && offer == incoming)
        {
            incoming = null;
            if (offer.status == OfferStatus.Cancelled && dock != null)
                Say($"{offer.from.DisplayName} took their offer back.");
            else if (offer.status != OfferStatus.Cancelled)
                Say(ResultLine(offer, result, proposer: false));
            if (page == Page.Incoming)
                ShowDocked();
        }
    }

    // ---------------------------------------------------------------- Each frame

    private void Update()
    {
        if (dock == null)
            return;
        if (dock.status == DockStatus.Requested && TradeParties.Same(dock.requester, ship))
        {
            if (!ship.IsFlying || Time.time - askedAt > requestTimeout)
            {
                ITradeParty other = Other;
                Docking.End(dock);
                Say($"{other.DisplayName} didn't answer. Try again later!");
            }
            return;
        }
        if (dock.status == DockStatus.Active)
        {
            if (Vector2.Distance(ship.Position, Other.Position) > session.DockingRules.breakRange)
                Docking.End(dock);
            else if (page == Page.Pick)
                NudgePrice();
        }
    }

    /// <summary>Left and right on the price row change it, repeating while held.</summary>
    private void NudgePrice()
    {
        if (FixedPrice || priceRow == null || navigate == null || eventSystem.currentSelectedGameObject != priceRow.gameObject)
        {
            heldDirection = 0;
            return;
        }
        float x = navigate.ReadValue<Vector2>().x;
        int direction = x > 0.5f ? 1 : x < -0.5f ? -1 : 0;
        if (direction != 0 && (direction != heldDirection || Time.unscaledTime >= repeatAt))
        {
            repeatAt = Time.unscaledTime + (direction != heldDirection ? 0.4f : 0.08f);
            priceTouched = true;
            SetPrice(price + direction * PriceStep(price));
        }
        heldDirection = direction;
    }

    public static int PriceStep(int price) => price < 100 ? 5 : price < 1000 ? 10 : 50;

    private void SetPrice(int value)
    {
        if (FixedPrice)
            price = value;
        else
            price = Mathf.Clamp(value, 0, picking == OfferKind.Sell ? 99999 : ship.Credits); // you can't offer credits you don't have
        if (priceRow != null)
            priceRow.SetText(PriceLabel, FixedPrice ? $"{price:N0} CR" : $"< {price:N0} CR >");
    }

    private string PriceLabel => picking switch
    {
        OfferKind.Sell => FixedPrice ? $"{Other.DisplayName} pays" : "Asking price",
        OfferKind.Buy => "You pay",
        _ => "Credits to give",
    };

    // ---------------------------------------------------------------- Pages

    private void ShowRequest()
    {
        Show(Page.Request, $"{Other.DisplayName} would like to dock");
        rows.Add("Dock and trade", "", null, () => Answer(true));
        rows.Add("No thanks", "", null, () => Answer(false));
        rows.Select(0);
    }

    private void Answer(bool approve)
    {
        if (dock == null)
            return;
        if (approve && Vector2.Distance(ship.Position, Other.Position) > session.DockingRules.breakRange)
        {
            Say($"{Other.DisplayName} drifted too far away to dock.");
            Docking.End(dock);
            return;
        }
        Docking.Answer(dock, approve);
    }

    private void ShowDocked()
    {
        ITradeParty other = Other;
        if (other == null)
            return;
        Show(Page.Docked, $"Docked with {other.DisplayName}\n<size=60%>You have {ship.Credits:N0} CR · {other.DisplayName} has {other.Credits:N0} CR</size>");
        rows.Add($"Sell to {other.DisplayName}", Count(ship), null, () => StartPick(OfferKind.Sell));
        rows.Add($"Buy from {other.DisplayName}", Count(other), null, () => StartPick(OfferKind.Buy));
        rows.Add("Give a gift", "", null, () => StartPick(OfferKind.Gift));
        foreach (QuickChatDefinition line in ChatLines())
            rows.Add(line.text, "", commsIcon, () => SendChat(line));
        rows.Add("Undock", "", null, () => Docking.End(dock));
        rows.Select(0);
    }

    private static string Count(ITradeParty party)
    {
        int n = 0;
        foreach (ItemInstance item in party.Cargo)
            if (DockingService.IsTradeable(item))
                n++;
        return n == 1 ? "1 item" : $"{n} items";
    }

    private void StartPick(OfferKind kind)
    {
        picking = kind;
        chosen.Clear();
        price = 0;
        priceTouched = false;
        ShowPick(0);
    }

    private void ShowPick(int select)
    {
        ITradeParty other = Other;
        ITradeParty source = picking == OfferKind.Buy ? other : ship;
        Show(Page.Pick, picking switch
        {
            OfferKind.Sell when FixedPrice => $"Sell to {other.DisplayName}\n<size=60%>Pick items to sell at {other.DisplayName}'s prices</size>",
            OfferKind.Buy when FixedPrice => $"Buy from {other.DisplayName}\n<size=60%>Pick items to buy at {other.DisplayName}'s prices</size>",
            OfferKind.Sell => $"Sell to {other.DisplayName}\n<size=60%>Pick items, set your price, then send</size>",
            OfferKind.Buy => $"Buy from {other.DisplayName}\n<size=60%>Pick items, set what you'll pay, then send</size>",
            _ => $"A gift for {other.DisplayName}\n<size=60%>Pick items and credits to give</size>",
        });

        bool any = false;
        foreach (ItemInstance item in source.Cargo)
        {
            if (!DockingService.IsTradeable(item))
                continue;
            any = true;
            string id = item.instanceId;
            bool picked = chosen.Contains(id);
            int itemPrice = ItemPrice(item);
            ListRow row = itemPrice < 0
                ? rows.Add(session.Items.NameOf(item), "Not wanted", null, null)
                : rows.Add((picked ? chosenMark : "") + session.Items.NameOf(item), $"{itemPrice:N0} CR", null, () => Toggle(id));
            if (row != null && item.Definition != null)
                row.SetIcon(item.Definition.icon);
        }
        if (!any)
            rows.Add(picking == OfferKind.Buy ? $"{other.DisplayName} has nothing to trade" : "Your hold has nothing to trade", "", null, null);

        priceRow = rows.Add(PriceLabel, "", null, null);
        SetPrice(price);
        rows.Add("Send offer", "", commsIcon, Send);
        rows.Add("Back", "", null, ShowDocked);
        rows.Select(select);
    }

    private void Toggle(string instanceId)
    {
        int at = rows.SelectedIndex;
        if (!chosen.Remove(instanceId))
            chosen.Add(instanceId);
        if (FixedPrice || (!priceTouched && picking != OfferKind.Gift))
            price = SuggestedPrice();
        ShowPick(at);
    }

    /// <summary>The chosen items at their prices: an NPC's set price, else the starting price to change.</summary>
    private int SuggestedPrice()
    {
        ITradeParty source = picking == OfferKind.Buy ? Other : ship;
        int total = 0;
        foreach (string id in chosen)
            total += Mathf.Max(0, ItemPrice(source.FindCargo(id)));
        return total;
    }

    /// <summary>An item's price in this trade: the NPC's set price (-1 if it won't take it), else the local price.</summary>
    private int ItemPrice(ItemInstance item) =>
        dock != null && dock.Npc != null ? npcDocking.Quote(dock.Npc, item, picking) : session.LocalPrice(item);

    private void Send()
    {
        if (Docking.Propose(dock, ship, picking, chosen, price) == null)
            Say(picking == OfferKind.Gift ? "Pick an item or some credits to give first." : "Pick at least one item first.");
    }

    private void ShowWaiting(TradeOffer offer)
    {
        Show(Page.Waiting, $"Waiting for {offer.to.DisplayName}...");
        AddOfferRows(offer, mine: true);
        rows.Add("Take the offer back", "", null, () => Docking.Cancel(offer));
        rows.Select(rows.Count - 1);
    }

    private void ShowIncoming()
    {
        TradeOffer offer = incoming;
        string from = offer.from.DisplayName;
        Show(Page.Incoming, offer.kind switch
        {
            OfferKind.Sell => $"{from} would like to sell you",
            OfferKind.Buy => $"{from} would like to buy",
            _ => $"{from} has a gift for you!",
        });
        AddOfferRows(offer, mine: false);
        rows.Add(offer.kind == OfferKind.Gift ? "Accept the gift" : "Accept", "", null, () => Docking.Respond(offer, true));
        rows.Add("No thanks", "", null, () => Docking.Respond(offer, false));
        rows.Select(rows.Count - 2);
    }

    private void AddOfferRows(TradeOffer offer, bool mine)
    {
        foreach (string id in offer.instanceIds)
        {
            ItemInstance item = offer.ItemGiver.FindCargo(id);
            if (item == null)
                continue;
            ListRow row = rows.Add(session.Items.NameOf(item), $"worth {session.LocalPrice(item):N0} CR", null, null);
            if (row != null && item.Definition != null)
                row.SetIcon(item.Definition.icon);
        }
        if (offer.kind == OfferKind.Gift)
        {
            if (offer.credits > 0)
                rows.Add("Credits", $"+{offer.credits:N0} CR", null, null);
        }
        else
        {
            bool iPay = TradeParties.Same(offer.Payer, ship);
            rows.Add(iPay ? (mine ? "You offer" : "You pay") : (mine ? "You ask" : "They pay you"), $"{offer.credits:N0} CR", null, null);
        }
    }

    private List<QuickChatDefinition> ChatLines()
    {
        var lines = new List<QuickChatDefinition>();
        foreach (QuickChatDefinition line in session.Content.All<QuickChatDefinition>())
            if (line.kind == QuickChatDefinition.Kind.Chat)
                lines.Add(line);
        lines.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : string.CompareOrdinal(a.Id, b.Id));
        return lines;
    }

    private void SendChat(QuickChatDefinition line)
    {
        ship.Post($"You → {Other.DisplayName}", line.text);
        Docking.Chat(dock, ship, line);
    }

    /// <summary>Another crew's quick-chat line (NPCs answer through NpcDocking).</summary>
    private void OnChatted(ITradeParty from, ITradeParty to, QuickChatDefinition line)
    {
        if (TradeParties.Same(to, ship) && !from.IsNpc)
            ship.Post(from.DisplayName, line.text);
    }

    // ---------------------------------------------------------------- Lines

    private static string ResultLine(TradeOffer offer, TradeResult result, bool proposer)
    {
        ITradeParty me = proposer ? offer.from : offer.to;
        ITradeParty otherParty = proposer ? offer.to : offer.from;
        string other = otherParty.DisplayName;
        int n = offer.instanceIds.Count;
        string things = n == 0 ? "credits" : n == 1 ? "1 item" : $"{n} items";
        switch (result)
        {
            case TradeResult.Done:
                if (offer.kind == OfferKind.Gift)
                    return otherParty.IsNpc ? "" : proposer ? $"{other} loved your gift!" : $"You got a gift from {other}!";
                bool iGotItems = TradeParties.Same(offer.ItemTaker, me);
                return iGotItems ? $"Trade done! {things} aboard for {offer.credits:N0} CR."
                                 : $"Trade done! {things} sold for {offer.credits:N0} CR.";
            case TradeResult.NoRoom:
                return TradeParties.Same(offer.ItemTaker, me) ? "Your hold is too full for that." : $"{other}'s hold is too full for that.";
            case TradeResult.NotEnoughCredits:
                return TradeParties.Same(offer.Payer, me) ? "You don't have enough credits for that." : $"{other} doesn't have enough credits for that.";
            case TradeResult.ItemGone:
                return "Some of those items aren't aboard any more.";
            case TradeResult.NotDocked:
                return "You're not docked any more.";
            default:
                return proposer && !otherParty.IsNpc ? $"{other} said no thanks." : ""; // NPCs say why themselves
        }
    }

    private void Say(string text)
    {
        if (!string.IsNullOrEmpty(text))
            ship.Post("Ship AI", text);
    }

    // ---------------------------------------------------------------- Open and close

    private void Show(Page next, string heading)
    {
        if (page == Page.Closed)
        {
            panel.SetActive(true);
            ship.Input.SwitchCurrentActionMap("UI");
        }
        page = next;
        priceRow = null;
        title.text = heading;
        rows.Clear();
    }

    private void Hide()
    {
        incoming = null;
        priceRow = null;
        if (page == Page.Closed)
            return;
        page = Page.Closed;
        rows?.Clear();
        panel.SetActive(false);
        eventSystem.SetSelectedGameObject(null);
        if (ship.Input.currentActionMap != null && ship.Input.currentActionMap.name == "UI")
            ship.Input.SwitchCurrentActionMap("Player");
    }

    /// <summary>Docked ships stop, and their tools switch off.</summary>
    private void HoldStill()
    {
        ship.Body.linearVelocity = Vector2.zero;
        ship.Body.angularVelocity = 0f;
        ship.Systems.SetSystemActive(false, false);
    }

    private void OnCancel(InputAction.CallbackContext _)
    {
        switch (page)
        {
            case Page.Request: Answer(false); break;
            case Page.Pick: ShowDocked(); break;
            case Page.Waiting: Docking.Cancel(dock?.pending); break;
            case Page.Incoming: if (incoming != null) Docking.Respond(incoming, false); break;
        }
    }
}
