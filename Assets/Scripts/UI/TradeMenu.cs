using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Ship-to-ship docking on one crew's flight HUD (step 12). Answers dock requests, then, while
/// docked, sells, buys and gives items, fuel and credits through offers the other Pilot (or NPC trader,
/// answered by NpcDocking) accepts or declines. Docked ships hold still with the crew's input on the UI controls. The rules live in
/// DockingService; this only shows them.
/// </summary>
public class TradeMenu : MonoBehaviour
{
    private enum Page { Closed, Request, Docked, Pick, Confirm, Waiting, Incoming }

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
    [Tooltip("Unused since trades became one item at a time; remove once confirmed.")]
    [SerializeField] private string chosenMark = "[x] ";

    private InputAction cancel, navigate;
    private bool started;
    private RowList rows;
    private Page page;
    private DockingSession dock;
    private TradeOffer incoming;
    private OfferKind picking;
    /// <summary>The item on the Confirm page, or null for gifted credits.</summary>
    private string offerItem;
    private int price;
    private ListRow priceRow;
    /// <summary>Fuel on the Confirm page (0 when it's an item or credits).</summary>
    private int offerFuel;
    private ListRow amountRow;
    private const int FuelStep = 5;
    private float askedAt;
    private int heldDirection;
    private float repeatAt;

    public bool IsOpen => page != Page.Closed;

    private DockingService Docking => session.Docking;
    private ITradeParty Other => dock != null ? dock.Other(ship) : null;
    /// <summary>Selling to or buying from an NPC: it names its price, which can't be changed.</summary>
    private bool FixedPrice => dock != null && dock.Npc != null && picking != OfferKind.Gift;
    /// <summary>The Confirm page's price row can be changed with left and right.</summary>
    private bool PriceAdjustable => !FixedPrice && !(picking == OfferKind.Gift && (offerItem != null || offerFuel > 0));

    private ITradeParty FuelGiver => picking == OfferKind.Buy ? Other : ship;
    private ITradeParty FuelTaker => picking == OfferKind.Buy ? ship : Other;
    /// <summary>The most fuel this trade can move: what the giver can spare and the taker's tank can hold.</summary>
    private int MaxFuel => Mathf.FloorToInt(Mathf.Min(Docking.FuelToSpare(FuelGiver), DockingService.FuelRoom(FuelTaker)) + 0.001f);
    private float FuelPrice => session.Markets.Settings.fuelPrice;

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
                Say(DialogTriggers.DockedWith, ("other", other.DisplayName));
                ShowDocked();
                break;
            case DockStatus.Declined:
                if (TradeParties.Same(s.requester, ship))
                    Say(DialogTriggers.DockDeclined, ("other", other.DisplayName));
                dock = null;
                Hide();
                break;
            case DockStatus.Ended:
                if (page != Page.Closed && page != Page.Request)
                    Say(DialogTriggers.Undocked, ("other", other.DisplayName));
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
                SayResult(offer, result, proposer: true);
            if (page == Page.Waiting && dock != null)
                ShowPick(0); // straight back to the list for the next trade
        }
        else if (TradeParties.Same(offer.to, ship) && offer == incoming)
        {
            incoming = null;
            if (offer.status == OfferStatus.Cancelled && dock != null)
                Say(DialogTriggers.OfferWithdrawn, ("other", offer.from.DisplayName));
            else if (offer.status != OfferStatus.Cancelled)
                SayResult(offer, result, proposer: false);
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
            // NPCs answer and fly over in their own time (NpcDocking gives up if it can't reach you)
            if (!ship.IsFlying || (!Other.IsNpc && Time.time - askedAt > requestTimeout))
            {
                ITradeParty other = Other;
                Docking.End(dock);
                Say(DialogTriggers.DockNoAnswer, ("other", other.DisplayName));
            }
            return;
        }
        if (dock.status == DockStatus.Active)
        {
            if (Vector2.Distance(ship.Position, Other.Position) > session.DockingRules.breakRange)
                Docking.End(dock);
            else if (page == Page.Confirm)
                Nudge();
        }
    }

    /// <summary>Left and right on the fuel amount or price row change it, repeating while held.</summary>
    private void Nudge()
    {
        GameObject selected = eventSystem.currentSelectedGameObject;
        bool onAmount = amountRow != null && selected == amountRow.gameObject;
        bool onPrice = PriceAdjustable && priceRow != null && selected == priceRow.gameObject;
        if ((!onAmount && !onPrice) || navigate == null)
        {
            heldDirection = 0;
            return;
        }
        float x = navigate.ReadValue<Vector2>().x;
        int direction = x > 0.5f ? 1 : x < -0.5f ? -1 : 0;
        if (direction != 0 && (direction != heldDirection || Time.unscaledTime >= repeatAt))
        {
            repeatAt = Time.unscaledTime + (direction != heldDirection ? 0.4f : 0.08f);
            if (onAmount)
                SetFuel(direction > 0 ? (offerFuel / FuelStep + 1) * FuelStep : (offerFuel - 1) / FuelStep * FuelStep);
            else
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

    /// <summary>Sets the fuel amount (whole units, up to MaxFuel); its price follows it.</summary>
    private void SetFuel(int value)
    {
        int max = MaxFuel;
        offerFuel = Mathf.Clamp(value, Mathf.Min(1, max), max);
        if (amountRow != null)
            amountRow.SetText("Fuel", $"< {offerFuel} of {max} >");
        if (priceRow != null)
            SetPrice(dock.Npc != null ? npcDocking.FuelQuote(offerFuel) : Mathf.RoundToInt(offerFuel * FuelPrice));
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
            Say(DialogTriggers.DockDriftedAway, ("other", Other.DisplayName));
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
        Show(Page.Docked, $"Docked with {other.DisplayName}\n<size=60%>You have {ship.Credits:N0} CR, {Mathf.FloorToInt(ship.Fuel)} fuel · {other.DisplayName} has {other.Credits:N0} CR</size>");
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
        ShowPick(0);
    }

    /// <summary>The items on offer for this kind of trade, each with its price. Picking one asks to confirm.</summary>
    private void ShowPick(int select)
    {
        ITradeParty other = Other;
        ITradeParty source = picking == OfferKind.Buy ? other : ship;
        Show(Page.Pick, picking switch
        {
            OfferKind.Sell => $"Sell to {other.DisplayName}",
            OfferKind.Buy => $"Buy from {other.DisplayName}",
            _ => $"A gift for {other.DisplayName}",
        });

        AddFuelRow();
        bool any = false;
        foreach (ItemInstance item in source.Cargo)
        {
            if (!DockingService.IsTradeable(item))
                continue;
            any = true;
            ItemInstance chosen = item;
            int itemPrice = ItemPrice(item);
            ListRow row = itemPrice < 0
                ? rows.Add(session.Items.NameOf(item), "Not wanted", null, null)
                : rows.Add(session.Items.NameOf(item), $"{itemPrice:N0} CR", null, () => ShowConfirm(chosen));
            if (row != null && item.Definition != null)
                row.SetIcon(item.Definition.icon);
        }
        if (!any)
            rows.Add(picking == OfferKind.Buy ? $"{other.DisplayName} has nothing to trade" : "Your hold has nothing to trade", "", null, null);
        if (picking == OfferKind.Gift)
            rows.Add("Give credits", "", null, () => ShowConfirm(null));
        rows.Add("Back", "", null, ShowDocked);
        rows.Select(select);
    }

    /// <summary>The Fuel row, or why fuel can't go this way. NPC traders only sell fuel.</summary>
    private void AddFuelRow()
    {
        if (Other.IsNpc && picking != OfferKind.Buy)
            return;
        ITradeParty giver = FuelGiver, taker = FuelTaker;
        bool mineGoes = TradeParties.Same(giver, ship);
        string why = Docking.FuelToSpare(giver) < 1f
            ? (mineGoes ? "Keeping your reserve" : $"{giver.DisplayName} has none to spare")
            : DockingService.FuelRoom(taker) < 1f
                ? (mineGoes ? $"{taker.DisplayName}'s tank is full" : "Your tank is full")
                : null;
        string detail = why ?? (Other.IsNpc ? $"{npcDocking.FuelQuote(FuelStep):N0} CR per {FuelStep}" : $"up to {MaxFuel}");
        rows.Add("Fuel", detail, null, why == null ? new UnityEngine.Events.UnityAction(ShowFuelConfirm) : null);
    }

    /// <summary>How much fuel (left and right, in steps of 5) and, unless it's a gift, its price.</summary>
    private void ShowFuelConfirm()
    {
        string other = Other.DisplayName;
        Show(Page.Confirm, picking switch
        {
            OfferKind.Sell => $"Sell fuel to {other}?",
            OfferKind.Buy => $"Buy fuel from {other}?",
            _ => $"Give fuel to {other}?",
        });
        offerItem = null;
        amountRow = rows.Add("Fuel", "", null, null);
        if (picking != OfferKind.Gift)
            priceRow = rows.Add(PriceLabel, "", null, null);
        SetFuel(Mathf.Min(MaxFuel, 4 * FuelStep));
        rows.Add("Confirm", "", commsIcon, Send);
        rows.Add("Cancel", "", null, () => ShowPick(0));
        rows.Select(0);
    }

    /// <summary>
    /// One item (or, for a gift, credits when item is null) and its price, then Confirm or Cancel.
    /// The price can be changed with left and right only between crews and for gifted credits.
    /// </summary>
    private void ShowConfirm(ItemInstance item)
    {
        offerItem = item?.instanceId;
        string other = Other.DisplayName;
        string name = item != null ? session.Items.NameOf(item) : "";
        Show(Page.Confirm, picking switch
        {
            OfferKind.Sell => $"Sell {name} to {other}?",
            OfferKind.Buy => $"Buy {name} from {other}?",
            _ => item != null ? $"Give {name} to {other}?" : $"Give credits to {other}?",
        });

        bool giftItem = picking == OfferKind.Gift && item != null;
        if (!giftItem)
        {
            priceRow = rows.Add(PriceLabel, "", null, null);
            SetPrice(item != null ? Mathf.Max(0, ItemPrice(item)) : Mathf.Min(PriceStep(0) * 2, ship.Credits));
        }
        rows.Add("Confirm", "", commsIcon, Send);
        rows.Add("Cancel", "", null, () => ShowPick(0));
        rows.Select(item == null ? 0 : rows.Count - 2); // credits start on the amount, items on Confirm
    }

    /// <summary>An item's price in this trade: the NPC's set price (-1 if it won't take it), else the local price.</summary>
    private int ItemPrice(ItemInstance item)
    {
        if (dock == null || dock.Npc == null)
            return session.LocalPrice(item, ship.Position);
        ITradeParty holder = picking == OfferKind.Buy ? Other : ship;
        return npcDocking.Quote(dock.Npc, item, picking, holder.Cargo);
    }

    private void Send()
    {
        var items = offerItem != null ? new[] { offerItem } : new string[0];
        int credits = picking == OfferKind.Gift && (offerItem != null || offerFuel > 0) ? 0 : price;
        if (Docking.Propose(dock, ship, picking, items, credits, offerFuel) == null)
            Say(DialogTriggers.TradePickCredits);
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
            ListRow row = rows.Add(session.Items.NameOf(item), $"worth {session.LocalPrice(item, ship.Position):N0} CR", null, null);
            if (row != null && item.Definition != null)
                row.SetIcon(item.Definition.icon);
        }
        if (offer.fuel > 0)
            rows.Add("Fuel", $"{offer.fuel} (worth {Mathf.RoundToInt(offer.fuel * FuelPrice):N0} CR)", null, null);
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
        ship.Post($"You → {Other.DisplayName}", line.text, DialogChannel.PlayerComms);
        Docking.Chat(dock, ship, line);
    }

    /// <summary>Another crew's quick-chat line (NPCs answer through NpcDocking).</summary>
    private void OnChatted(ITradeParty from, ITradeParty to, QuickChatDefinition line)
    {
        if (TradeParties.Same(to, ship) && !from.IsNpc)
            ship.Post(from.DisplayName, line.text, DialogChannel.PlayerComms);
    }

    // ---------------------------------------------------------------- Lines

    /// <summary>The Ship AI's line for how an offer turned out, from this crew's side.</summary>
    private void SayResult(TradeOffer offer, TradeResult result, bool proposer)
    {
        string trigger = ResultTrigger(offer, result, proposer);
        if (trigger == null)
            return;
        ITradeParty otherParty = proposer ? offer.to : offer.from;
        int n = offer.instanceIds.Count;
        Say(trigger, ("other", otherParty.DisplayName), ("price", offer.credits.ToString("N0")),
            ("things", n > 0 ? (n == 1 ? "1 item" : $"{n} items") : offer.fuel > 0 ? $"{offer.fuel} fuel" : "credits"));
    }

    /// <summary>Which line fits the result, or null for none (NPCs say why they refused themselves).</summary>
    private static string ResultTrigger(TradeOffer offer, TradeResult result, bool proposer)
    {
        ITradeParty me = proposer ? offer.from : offer.to;
        ITradeParty otherParty = proposer ? offer.to : offer.from;
        switch (result)
        {
            case TradeResult.Done:
                if (offer.kind == OfferKind.Gift)
                    return otherParty.IsNpc ? null : proposer ? DialogTriggers.GiftLoved : DialogTriggers.GiftReceived;
                return TradeParties.Same(offer.ItemTaker, me) ? DialogTriggers.TradeBought : DialogTriggers.TradeSold;
            case TradeResult.NoRoom:
                return TradeParties.Same(offer.ItemTaker, me) ? DialogTriggers.TradeHoldFullOurs : DialogTriggers.TradeHoldFullTheirs;
            case TradeResult.NotEnoughCredits:
                return TradeParties.Same(offer.Payer, me) ? DialogTriggers.TradeNoCreditsOurs : DialogTriggers.TradeNoCreditsTheirs;
            case TradeResult.NotEnoughFuel:
                return TradeParties.Same(offer.ItemGiver, me) ? DialogTriggers.TradeFuelLowOurs : DialogTriggers.TradeFuelLowTheirs;
            case TradeResult.TankFull:
                return TradeParties.Same(offer.ItemTaker, me) ? DialogTriggers.TradeTankFullOurs : DialogTriggers.TradeTankFullTheirs;
            case TradeResult.ItemGone:
                return DialogTriggers.TradeItemsGone;
            case TradeResult.NotDocked:
                return DialogTriggers.TradeNotDocked;
            default:
                return proposer && !otherParty.IsNpc ? DialogTriggers.TradeDeclined : null;
        }
    }

    private void Say(string trigger, params (string key, string value)[] tokens) => ship.Say(trigger, tokens);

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
        amountRow = null;
        offerFuel = 0;
        title.text = heading;
        rows.Clear();
    }

    private void Hide()
    {
        incoming = null;
        priceRow = null;
        amountRow = null;
        offerFuel = 0;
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
            case Page.Confirm: ShowPick(0); break;
            case Page.Waiting: Docking.Cancel(dock?.pending); break;
            case Page.Incoming: if (incoming != null) Docking.Respond(incoming, false); break;
        }
    }
}
