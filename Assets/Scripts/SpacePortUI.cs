using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
/// <summary>
/// The port menu for the ship docked at its SpacePortManager: Sell, Buy and Upgrades pages.
/// Row templates need a ListRow component on their root.
/// </summary>
public class SpacePortUI : MonoBehaviour
{
    [Tooltip("The ship this menu belongs to (step 11a: one dock menu per ship, in its own view).")]
    [SerializeField, Required] private Ship ship;
    [Tooltip("The port the ship is docked at. Set when it docks; the Inspector value isn't needed.")]
    [SerializeField] private SpacePortManager port;
    [SerializeField, Required] private GameObject menuPanel;
    [SerializeField, Required] private Transform contentParent;
    [Tooltip("Row template with a ListRow component (also used for market and upgrade rows unless set below).")]
    [SerializeField, Required] private GameObject soldItemPrefab;
    [SerializeField] private PlayerCredits currentPlayerCredits;
    [SerializeField, Required] private GameObject gameCam;
    [Tooltip("Hidden while docked (the flight HUD), shown again on launch.")]
    [SerializeField] private GameObject[] hideWhileDocked = new GameObject[0];
    [Tooltip("Sell all cargo automatically 2 seconds after docking (the old behaviour). Off = sell with the item buttons or a Sell All button.")]
    [SerializeField] private bool autoSellOnDock = false;
    public Animator animator;

    [Header("Launching")]
    [Tooltip("On the menu panel: greys out and locks the whole menu the moment Launch is pressed.")]
    [SerializeField, Required] private CanvasGroup menuGroup;
    [Tooltip("The Launch buttons' labels; they read the launching text until the ship has left.")]
    [SerializeField] private TMPro.TextMeshProUGUI[] launchLabels = new TMPro.TextMeshProUGUI[0];
    [SerializeField] private string launchingText = "Launching...";

    [Header("Pages")]
    [Tooltip("Objects shown on the Sell page: the Inventory list, the Sell All button...")]
    [SerializeField] private GameObject[] sellPage = new GameObject[0];
    [Tooltip("Objects shown on the Upgrades page: the upgrade buttons.")]
    [SerializeField] private GameObject[] upgradesPage = new GameObject[0];
    [Tooltip("Objects shown on the Buy page: the market list.")]
    [SerializeField] private GameObject[] buyPage = new GameObject[0];
    [Tooltip("Tab button that opens the Sell page (greyed out while that page is showing).")]
    [SerializeField] private Button sellTab;
    [Tooltip("Tab button that opens the Upgrades page (greyed out while that page is showing).")]
    [SerializeField] private Button upgradesTab;
    [Tooltip("Tab button that opens the Buy page. Hidden at ports without the Buy service.")]
    [SerializeField] private Button buyTab;
    [Tooltip("Optional: greyed out when there's nothing to sell.")]
    [SerializeField] private Button sellAllButton;
    [Tooltip("Optional: text shown on the Sell page when the hold is empty.")]
    [SerializeField] private GameObject emptyCargoMessage;

    [Header("Buy page")]
    [Tooltip("Parent of the market rows (a scroll view's Content).")]
    [SerializeField] private Transform buyContentParent;
    [Tooltip("Row template with \"Name\" and \"Value\" texts. Empty = the sell row template.")]
    [SerializeField] private GameObject buyItemPrefab;
    [Tooltip("Optional: text shown on the Buy page when the port has nothing for sale.")]
    [SerializeField] private GameObject emptyMarketMessage;

    [Header("Upgrades page")]
    [Tooltip("Parent of the upgrade rows (a scroll view's Content). Empty = the old upgrade buttons only.")]
    [SerializeField] private Transform upgradesContentParent;
    [Tooltip("Row template with \"Name\" and \"Value\" texts. Empty = the market row template.")]
    [SerializeField] private GameObject upgradeRowPrefab;
    [Tooltip("Optional: text shown on the Upgrades page when this port has nothing to offer.")]
    [SerializeField] private GameObject emptyUpgradesMessage;

    [Header("Repairs page")]
    [Tooltip("Objects shown on the Repairs page: the repair list, Repair All...")]
    [SerializeField] private GameObject[] repairsPage = new GameObject[0];
    [Tooltip("Tab button that opens the Repairs page. Hidden at ports without the Repair service.")]
    [SerializeField] private Button repairsTab;
    [Tooltip("Parent of the repair rows (a scroll view's Content).")]
    [SerializeField] private Transform repairsContentParent;
    [Tooltip("Optional: greyed out when nothing needs repairing.")]
    [SerializeField] private Button repairAllButton;

    [Header("Deliveries page")]
    [Tooltip("Objects shown on the Deliveries page: the delivery list, the arrivals banner...")]
    [SerializeField] private GameObject[] deliveriesPage = new GameObject[0];
    [Tooltip("Tab button that opens the Deliveries page. Shown at ports with the Deliveries service, or while passengers are aboard.")]
    [SerializeField] private Button deliveriesTab;
    [Tooltip("Parent of the delivery rows (a scroll view's Content).")]
    [SerializeField] private Transform deliveriesContentParent;
    [Tooltip("Optional: says who just arrived and what it paid.")]
    [SerializeField] private TMPro.TextMeshProUGUI deliveryBanner;
    [SerializeField] private Sprite passengerIcon;

    [Header("Goals page (step 15)")]
    [Tooltip("Objects shown on the Goals page: the goal board text and the hand-in list.")]
    [SerializeField] private GameObject[] goalsPage = new GameObject[0];
    [Tooltip("Tab button that opens the Goals page (shown at every port).")]
    [SerializeField] private Button goalsTab;
    [Tooltip("Parent of the hand-in rows (a scroll view's Content).")]
    [SerializeField] private Transform goalsContentParent;
    [Tooltip("The goal board: the goal here (story, progress, time left, top crews), or where goals are running.")]
    [SerializeField] private TMPro.TextMeshProUGUI goalBoardText;
    [SerializeField] private Sprite goalIcon;

    [Header("Crew page (step 15d)")]
    [Tooltip("Objects shown on the Crew page: the badge text and the engine trail list.")]
    [SerializeField] private GameObject[] crewPage = new GameObject[0];
    [Tooltip("Tab button that opens the Crew page (shown at every port).")]
    [SerializeField] private Button crewTab;
    [Tooltip("Parent of the engine trail rows (a scroll view's Content).")]
    [SerializeField] private Transform crewContentParent;
    [Tooltip("The crew's badges from community goals they helped meet.")]
    [SerializeField] private TMPro.TextMeshProUGUI crewBadgesText;
    [Tooltip("Icon on the engine trail rows, tinted with each trail's colour.")]
    [SerializeField] private Sprite trailIcon;

    [Header("Controller and icons")]
    [Tooltip("The scene's EventSystem: a gamepad starts on the first row of each page.")]
    [SerializeField, Required] private UnityEngine.EventSystems.EventSystem eventSystem;
    [Tooltip("UI action that shows the previous tab (LB / Q).")]
    [SerializeField, Required] private UnityEngine.InputSystem.InputActionReference previousTab;
    [Tooltip("UI action that shows the next tab (RB / E).")]
    [SerializeField, Required] private UnityEngine.InputSystem.InputActionReference nextTab;
    [Tooltip("Optional: shows cargo used / max on every page.")]
    [SerializeField] private TMPro.TextMeshProUGUI cargoText;
    [SerializeField] private Sprite hullIcon;
    [SerializeField] private Sprite cargoIcon;
    [SerializeField] private Sprite laserIcon;
    [SerializeField] private Sprite tractorIcon;
    [SerializeField] private Sprite thrustersIcon;
    [SerializeField] private Sprite hyperdriveIcon;
    [Tooltip("Icon on the fuel row of the Repairs page (step 16b).")]
    [SerializeField] private Sprite fuelIcon;

    [Header("Market events")]
    [Tooltip("Optional: shows the market events running at this port (hidden when there are none).")]
    [SerializeField] private TMPro.TextMeshProUGUI marketEventText;

    private EconomySimulation subscribedEconomy;

    private enum Page { Sell, Upgrades, Buy, Repairs, Deliveries, Goals, Crew }
    private Page page = Page.Sell;

    /// <summary>The sell row for each cargo instance, by instanceId.</summary>
    private readonly Dictionary<string, GameObject> sellButtons = new Dictionary<string, GameObject>();
    /// <summary>The market row for each item, by itemId.</summary>
    private readonly Dictionary<string, GameObject> buyButtons = new Dictionary<string, GameObject>();
    private int upgradeRowCount;
    /// <summary>Passengers who arrived on this visit (shown on the Deliveries page until launch).</summary>
    private readonly List<DeliveryResult> arrivals = new List<DeliveryResult>();
    /// <summary>The Deliveries row for each passenger aboard, so its bonus countdown can tick.</summary>
    private readonly Dictionary<DeliveryState, GameObject> carryingRows = new Dictionary<DeliveryState, GameObject>();
    private float nextCountdownRefresh;

    /// <summary>The ship at the port (one ship for now; several is step 11).</summary>
    private Ship CurrentShip => port != null ? ship : null;

    private SpacePortDefinition CurrentPort => port != null ? port.Port : null;
    private string CurrentPortId => CurrentPort != null ? CurrentPort.Id : "";
    private GameSession Session => port != null ? port.Session : null;
    private MarketService Markets => Session != null ? Session.Markets : null;

    private bool PortOffers(SpacePortDefinition.PortServices service) =>
        CurrentPort != null && (CurrentPort.services & service) != 0;

    /// <summary>The ship AI line for the docked crew.</summary>
    private void Say(string messageId, params (string key, string value)[] tokens)
    {
        Ship current = CurrentShip;
        if (current != null)
            current.Say(messageId, tokens);
    }

    private void Awake() => Wiring.Check(this);

    private UnityEngine.InputSystem.InputAction previousTabAction, nextTabAction;

    /// <summary>Listens to this ship's player's tab buttons (each player has their own copy of the actions).</summary>
    private void SubscribeTabs()
    {
        UnsubscribeTabs();
        previousTabAction = PlayerActions.For(ship.Input, previousTab);
        nextTabAction = PlayerActions.For(ship.Input, nextTab);
        if (previousTabAction != null) previousTabAction.performed += OnPreviousTab;
        if (nextTabAction != null) nextTabAction.performed += OnNextTab;
    }

    private void UnsubscribeTabs()
    {
        if (previousTabAction != null) previousTabAction.performed -= OnPreviousTab;
        if (nextTabAction != null) nextTabAction.performed -= OnNextTab;
        previousTabAction = nextTabAction = null;
    }

    private void OnDisable() => UnsubscribeTabs();

    private void OnPreviousTab(UnityEngine.InputSystem.InputAction.CallbackContext _) => CycleTab(-1);
    private void OnNextTab(UnityEngine.InputSystem.InputAction.CallbackContext _) => CycleTab(+1);

    /// <summary>Shows the previous or next tab this port offers (LB / RB).</summary>
    public void CycleTab(int step)
    {
        if (!MenuOpen)
            return;
        var pages = new List<Page> { Page.Sell };
        if (PortOffers(SpacePortDefinition.PortServices.Buy)) pages.Add(Page.Buy);
        if (PortOffers(SpacePortDefinition.PortServices.Upgrade)) pages.Add(Page.Upgrades);
        if (HasServicePage) pages.Add(Page.Repairs);
        if (HasDeliveriesTab) pages.Add(Page.Deliveries);
        if (goalsTab != null) pages.Add(Page.Goals);
        if (crewTab != null) pages.Add(Page.Crew);
        int index = Mathf.Max(0, pages.IndexOf(page));
        ShowPage(pages[(index + step + pages.Count) % pages.Count]);
    }

    /// <summary>Puts the gamepad on the page's first row (or its main button).</summary>
    private void SelectFirst()
    {
        if (eventSystem == null || !MenuOpen)
            return;
        Transform list = page switch
        {
            Page.Buy => buyContentParent,
            Page.Upgrades => upgradesContentParent,
            Page.Repairs => repairsContentParent,
            Page.Deliveries => deliveriesContentParent,
            Page.Goals => goalsContentParent,
            Page.Crew => crewContentParent,
            _ => contentParent,
        };
        Selectable target = null;
        if (list != null)
            for (int i = 0; i < list.childCount && target == null; i++)
                if (list.GetChild(i).TryGetComponent(out Button b) && b.interactable)
                    target = b;
        if (target == null)
            target = page == Page.Repairs ? repairAllButton : page == Page.Sell ? sellAllButton : null;
        if (target != null && target.isActiveAndEnabled)
            eventSystem.SetSelectedGameObject(target.gameObject);
    }

    /// <summary>Removes a list's rows now (so the new first row can be selected this frame).</summary>
    private static void ClearRows(Transform list)
    {
        for (int i = list.childCount - 1; i >= 0; i--)
        {
            Transform child = list.GetChild(i);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }
    }

    private Sprite SlotIcon(UpgradeSlot slot) => slot switch
    {
        UpgradeSlot.Cargo => cargoIcon,
        UpgradeSlot.MiningLaser => laserIcon,
        UpgradeSlot.Tractor => tractorIcon,
        UpgradeSlot.Thrusters => thrustersIcon,
        UpgradeSlot.Hyperdrive => hyperdriveIcon,
        _ => null,
    };

    private static void SetRowIcon(GameObject row, Sprite sprite)
    {
        if (row.TryGetComponent(out ListRow listRow))
            listRow.SetIcon(sprite);
    }

    private void UpdateCargoText()
    {
        Ship current = CurrentShip;
        if (cargoText != null && current != null)
            cargoText.text = $"Cargo {current.CargoUnitsUsed}/{current.CargoUnitsMax}";
    }

    /// <summary>
    /// The port calls this when the ship has landed. `start` is what the crew told Port Control they
    /// came for (step 13b); without it, arrivals show first, else Sell.
    /// </summary>
    public void OpenMenu(SpacePortManager at, DialogAction start = DialogAction.None)
    {
        port = at;
        SubscribeTabs();
        menuPanel.SetActive(true);
        //Swap Cameras:
        gameCam.SetActive(false);
        foreach (GameObject go in hideWhileDocked)
            if (go != null) go.SetActive(false);

        if (buyTab != null)
            buyTab.gameObject.SetActive(PortOffers(SpacePortDefinition.PortServices.Buy));
        if (upgradesTab != null)
            upgradesTab.gameObject.SetActive(PortOffers(SpacePortDefinition.PortServices.Upgrade));
        if (repairsTab != null)
            repairsTab.gameObject.SetActive(HasServicePage);
        if (deliveriesTab != null)
            deliveriesTab.gameObject.SetActive(HasDeliveriesTab);
        if (goalsTab != null)
            goalsTab.gameObject.SetActive(true);
        if (crewTab != null)
            crewTab.gameObject.SetActive(true);
        lastHandIn = "";
        int bonus = Session.ClaimGoalBonuses(CurrentShip);
        if (bonus > 0)
        {
            lastHandIn = $"Goal bonus: +{bonus:N0} CR. Thank you for helping!";
            Say(DialogTriggers.GoalBonusClaimed, ("credits", bonus.ToString("N0")));
        }

        RefreshList();
        RefreshMarket();
        switch (start)
        {
            case DialogAction.OpenSell: ShowSellPage(); break;
            case DialogAction.OpenBuy: ShowBuyPage(); break;
            case DialogAction.OpenUpgrades: ShowUpgradesPage(); break;
            case DialogAction.OpenRepairs: ShowRepairsPage(); break;
            case DialogAction.OpenDeliveries: ShowDeliveriesPage(); break;
            default:
                if (arrivals.Count > 0)
                    ShowDeliveriesPage();
                else if (bonus > 0 && goalsTab != null)
                    ShowGoalsPage();
                else
                    ShowSellPage();
                break;
        }
        SubscribeToEconomy();
        UpdateEventBanner();
        Session.RequestAutosave("dock");

        if (autoSellOnDock)
            StartCoroutine(sellAll());
    }

    /// <summary>Shows the item list and Sell All. Hook the Sell tab here.</summary>
    public void ShowSellPage() => ShowPage(Page.Sell);

    /// <summary>Shows the upgrade buttons. Hook the Upgrades tab here.</summary>
    public void ShowUpgradesPage() => ShowPage(Page.Upgrades);

    /// <summary>Shows the hull and parts with their condition and repair prices. Hook the Repairs tab here.</summary>
    public void ShowRepairsPage() => ShowPage(Page.Repairs);

    /// <summary>Shows passengers aboard and the port's delivery board. Hook the Deliveries tab here.</summary>
    public void ShowDeliveriesPage() => ShowPage(Page.Deliveries);

    /// <summary>Shows the community goal board and hand-ins. Hook the Goals tab here.</summary>
    public void ShowGoalsPage() => ShowPage(Page.Goals);

    /// <summary>Shows the crew's badges and engine trails. Hook the Crew tab here.</summary>
    public void ShowCrewPage() => ShowPage(Page.Crew);

    /// <summary>Shows what the port sells. Hook the Buy tab here.</summary>
    public void ShowBuyPage() => ShowPage(Page.Buy);

    private void ShowPage(Page newPage)
    {
        if (newPage == Page.Buy && !PortOffers(SpacePortDefinition.PortServices.Buy))
            newPage = Page.Sell;
        if (newPage == Page.Upgrades && !PortOffers(SpacePortDefinition.PortServices.Upgrade))
            newPage = Page.Sell;
        if (newPage == Page.Repairs && !HasServicePage)
            newPage = Page.Sell;
        if (newPage == Page.Deliveries && !HasDeliveriesTab)
            newPage = Page.Sell;
        if (newPage == Page.Goals && goalsTab == null)
            newPage = Page.Sell;
        if (newPage == Page.Crew && crewTab == null)
            newPage = Page.Sell;
        page = newPage;

        foreach (GameObject go in sellPage)
            if (go != null) go.SetActive(page == Page.Sell);
        foreach (GameObject go in buyPage)
            if (go != null) go.SetActive(page == Page.Buy);
        foreach (GameObject go in upgradesPage)
            if (go != null) go.SetActive(page == Page.Upgrades);
        foreach (GameObject go in repairsPage)
            if (go != null) go.SetActive(page == Page.Repairs);
        foreach (GameObject go in deliveriesPage)
            if (go != null) go.SetActive(page == Page.Deliveries);
        foreach (GameObject go in goalsPage)
            if (go != null) go.SetActive(page == Page.Goals);
        foreach (GameObject go in crewPage)
            if (go != null) go.SetActive(page == Page.Crew);
        if (goalsTab != null) goalsTab.interactable = page != Page.Goals;
        if (crewTab != null) crewTab.interactable = page != Page.Crew;
        if (deliveriesTab != null) deliveriesTab.interactable = page != Page.Deliveries;
        if (repairsTab != null) repairsTab.interactable = page != Page.Repairs;
        if (sellTab != null) sellTab.interactable = page != Page.Sell;
        if (upgradesTab != null) upgradesTab.interactable = page != Page.Upgrades;
        if (buyTab != null) buyTab.interactable = page != Page.Buy;

        if (page == Page.Buy)
            RefreshMarket();
        if (page == Page.Upgrades)
            RefreshUpgrades();
        if (page == Page.Repairs)
            RefreshRepairs();
        if (page == Page.Deliveries)
            RefreshDeliveries();
        if (page == Page.Goals)
            RefreshGoals();
        if (page == Page.Crew)
            RefreshCrew();
        UpdateCargoText();
        SelectFirst();
        UpdateSellControls();
    }

    /// <summary>Greys out Sell All and shows the empty messages.</summary>
    private void UpdateSellControls()
    {
        Ship current = CurrentShip;
        bool hasCargo = false;
        if (current != null)
            foreach (ItemInstance item in current.State.cargo)
                hasCargo |= !DeliveryService.IsPassenger(item);
        if (sellAllButton != null)
            sellAllButton.interactable = hasCargo;
        if (emptyCargoMessage != null)
            emptyCargoMessage.SetActive(page == Page.Sell && !hasCargo);
        if (emptyMarketMessage != null)
            emptyMarketMessage.SetActive(page == Page.Buy && buyButtons.Count == 0);
        if (emptyUpgradesMessage != null)
            emptyUpgradesMessage.SetActive(page == Page.Upgrades && upgradesContentParent != null && upgradeRowCount == 0);
    }

    /// <summary>
    /// Launches this ship back into space. Hook the Launch button here. The menu shows it at once
    /// (locked, "Launching...") while the doors open, and ignores further presses.
    /// </summary>
    public void Launch()
    {
        if (port == null || !MenuOpen || launching)
            return;
        ShowLaunching(true);
        port.Launch(ship);
        CloseMenu();
    }

    private bool launching;
    private string[] launchLabelTexts;

    private void ShowLaunching(bool on)
    {
        launching = on;
        menuGroup.interactable = !on;
        launchLabelTexts ??= Array.ConvertAll(launchLabels, l => l != null ? l.text : "");
        for (int i = 0; i < launchLabels.Length; i++)
            if (launchLabels[i] != null)
                launchLabels[i].text = on ? launchingText : launchLabelTexts[i];
    }

    public void CloseMenu()
    {
        UnsubscribeTabs();

        //call animation
        animator.Play("leaving");

        StartCoroutine(LeavePort());


    }

    IEnumerator LeavePort()
    {
        yield return new WaitForSeconds(5f);
        gameCam.SetActive(true);
        foreach (GameObject go in hideWhileDocked)
            if (go != null) go.SetActive(true);
        menuPanel.SetActive(false);
        arrivals.Clear();
        ShowLaunching(false);
    }

    // ---------------------------------------------------------------- Sell page

    public void RefreshList()
    {
        // 1. Clear existing UI items
        ClearRows(contentParent);
        sellButtons.Clear();

        // 2. Spawn a button for every individual item in cargo
        Ship current = CurrentShip;
        if (current == null)
            return;

        foreach (ItemInstance item in current.State.cargo)
        {
            if (DeliveryService.IsPassenger(item))
                continue; // passengers are on the Deliveries page; they're delivered, never sold
            GameObject btnObj = Instantiate(soldItemPrefab, contentParent);
            btnObj.name = $"Sell {item.itemId} [{item.ShortId}]";

            // 3. Hook up the click event, keyed by the instance (not its position in the list)
            Button button = RowButton(btnObj);
            string instanceId = item.instanceId;
            button.onClick.AddListener(() => SellItem(instanceId));
            sellButtons[instanceId] = btnObj;
        }

        UpdateSellPrices();
        UpdateSellControls();
    }

    /// <summary>
    /// Writes each cargo row's name and what it sells for here right now. Prices move after every
    /// unit sold, so this runs after each sale. Items bought here show the buyback price.
    /// </summary>
    private void UpdateSellPrices()
    {
        Ship current = CurrentShip;
        if (current == null)
            return;
        MarketService markets = Markets;
        string portId = CurrentPortId;

        foreach (ItemInstance item in current.State.cargo)
        {
            if (!sellButtons.TryGetValue(item.instanceId, out GameObject row) || row == null)
                continue;
            CollectibleItem definition = item.Definition;
            string itemName = Session != null ? Session.Items.NameOf(item) : item.itemId;
            if (MarketService.IsBuyback(portId, item))
                itemName += " (bought here)";
            string value = definition == null ? "?" :
                markets != null ? $"{markets.QuoteSale(portId, item)} CR" : $"{definition.baseValue} CR";
            SetRowText(row, itemName, value);
            SetRowIcon(row, Session != null ? Session.Items.IconOf(item) : null);
        }
    }

    IEnumerator sellAll()
    {
        yield return new WaitForSeconds(2.0f);
        SellAll();
    }

    /// <summary>Sells one cargo instance at this port's current price.</summary>
    public void SellItem(string instanceId)
    {
        if (Sell(instanceId))
        {
            Say(DialogTriggers.ItemSold);
            AfterTrade();
        }
    }

    /// <summary>Sells everythingin the docked ship's cargo, one unit at a time (each unit pays a little less). Hook a Sell All button here.</summary>
    public void SellAll()
    {
        Ship current = CurrentShip;
        if (current == null)
            return;

        int soldCount = 0;
        foreach (ItemInstance item in current.State.cargo.ToArray())
            if (Sell(item.instanceId))
                soldCount++;

        if (soldCount > 0)
        {
            Say(DialogTriggers.ItemSold);
            AfterTrade();
        }
    }

    /// <summary>Sells the instance through the market (pays the ship, moves stock, writes the ledger) and removes its row.</summary>
    private bool Sell(string instanceId)
    {
        Ship current = CurrentShip;
        MarketService markets = Markets;
        if (current == null || markets == null)
            return false;

        if (!markets.Sell(current, instanceId, CurrentPortId, out _))
            return false;

        if (sellButtons.TryGetValue(instanceId, out GameObject button))
        {
            if (button != null)
                Destroy(button);
            sellButtons.Remove(instanceId);
        }
        return true;
    }

    // ---------------------------------------------------------------- Buy page

    /// <summary>Rebuilds the market list: every item the port sells, with price and stock.</summary>
    public void RefreshMarket()
    {
        if (buyContentParent == null)
            return;
        ClearRows(buyContentParent);
        buyButtons.Clear();

        MarketService markets = Markets;
        if (markets == null || !PortOffers(SpacePortDefinition.PortServices.Buy))
        {
            UpdateSellControls();
            return;
        }

        GameObject template = buyItemPrefab != null ? buyItemPrefab : soldItemPrefab;
        foreach (MarketListing listing in markets.Listings(CurrentPortId))
        {
            GameObject row = Instantiate(template, buyContentParent);
            row.name = $"Buy {listing.item.Id}";
            Button button = RowButton(row);
            CollectibleItem item = listing.item;
            button.onClick.AddListener(() => BuyItem(item));
            buyButtons[item.Id] = row;
            UpdateBuyRow(row, listing);
            SetRowIcon(row, item.icon);
        }
        UpdateSellControls();
    }

    private static void UpdateBuyRow(GameObject row, MarketListing listing)
    {
        string name = listing.InStock ? $"{listing.item.itemName} ({listing.stock} in stock)" : $"{listing.item.itemName} (sold out)";
        SetRowText(row, name, $"{listing.price} CR");
        Button button = RowButton(row);
        if (button != null)
            button.interactable = listing.InStock;
    }

    /// <summary>Updates price and stock on the existing market rows (after a trade).</summary>
    private void UpdateBuyPrices()
    {
        MarketService markets = Markets;
        if (markets == null)
            return;
        foreach (MarketListing listing in markets.Listings(CurrentPortId))
            if (buyButtons.TryGetValue(listing.item.Id, out GameObject row) && row != null)
                UpdateBuyRow(row, listing);
    }

    /// <summary>Buys one unit of this item for the docked ship.</summary>
    public void BuyItem(CollectibleItem item)
    {
        Ship current = CurrentShip;
        MarketService markets = Markets;
        if (current == null || markets == null || item == null)
            return;

        BuyResult result = markets.Buy(current, CurrentPortId, item, current.SystemId, out _);
        switch (result)
        {
            case BuyResult.Bought:
                Say(DialogTriggers.PurchaseSuccess);
                RefreshList(); // the new item can be sold back from the Sell page
                AfterTrade();
                Session.RequestAutosave("purchase");
                break;
            case BuyResult.NotEnoughCredits:
                Say(DialogTriggers.InsufficientFunds);
                break;
            case BuyResult.NoRoom:
                Say(DialogTriggers.CargoBayUpgradeNeeded);
                break;
            case BuyResult.OutOfStock:
                UpdateBuyPrices();
                break;
            default:
                Debug.LogWarning($"[Market] Couldn't buy {item.Id} at {CurrentPortId}: {result}.");
                break;
        }
    }

    // ---------------------------------------------------------------- Upgrades page

    /// <summary>
    /// Rebuilds the Upgrades list: per slot, the installed part and the higher tiers this port sells,
    /// with the price after the trade-in refund for the old part.
    /// </summary>
    public void RefreshUpgrades()
    {
        if (upgradesContentParent == null)
            return;
        ClearRows(upgradesContentParent);
        upgradeRowCount = 0;

        GameObject template = upgradeRowPrefab != null ? upgradeRowPrefab : buyItemPrefab != null ? buyItemPrefab : soldItemPrefab;
        if (template == null || CurrentShip == null || !PortOffers(SpacePortDefinition.PortServices.Upgrade))
        {
            UpdateSellControls();
            return;
        }

        // Salvaged parts in the hold come first: they install for free.
        foreach (UpgradeShop.SalvageOffer salvage in port.SalvageOffers(CurrentShip))
        {
            GameObject row = Instantiate(template, upgradesContentParent);
            row.name = $"Install {salvage.item.itemId} [{salvage.item.ShortId}]";
            string instanceId = salvage.item.instanceId;
            RowButton(row).onClick.AddListener(() => InstallSalvage(instanceId));
            string name = $"Install {Session.Items.NameOf(salvage.item)} ({salvage.item.condition:P0}, from your hold)";
            string value = salvage.tradeIn > 0 ? $"Free (+{salvage.tradeIn} CR trade-in)" : "Free";
            if (salvage.replaces != null)
                value += $", replaces {salvage.replaces.DisplayName}";
            SetRowText(row, $"{SlotName(salvage.part.slot)}: {name}", value);
            SetRowIcon(row, Session.Items.IconOf(salvage.item));
            upgradeRowCount++;
        }

        foreach (UpgradeOffer offer in port.CurrentOffers(CurrentShip))
        {
            GameObject row = Instantiate(template, upgradesContentParent);
            row.name = $"Upgrade {offer.upgrade.Id}";
            Button button = RowButton(row);
            UpgradeDefinition upgrade = offer.upgrade;
            button.onClick.AddListener(() => BuyUpgrade(upgrade));
            button.interactable = offer.state == UpgradeOfferState.Available;
            SetRowText(row, $"{SlotName(upgrade.slot)}: {upgrade.DisplayName}", UpgradeValueText(offer));
            SetRowIcon(row, SlotIcon(upgrade.slot));
            upgradeRowCount++;
        }
        UpdateSellControls();
    }

    private static string UpgradeValueText(UpgradeOffer offer)
    {
        switch (offer.state)
        {
            case UpgradeOfferState.Installed:
                return "Installed";
            case UpgradeOfferState.NeedsPrerequisite:
                UpgradeDefinition needed = offer.upgrade.prerequisite;
                return needed != null ? $"Needs {needed.DisplayName}" : "Locked";
            case UpgradeOfferState.SoldElsewhere:
                return $"Only at a {string.Join(" or ", offer.upgrade.soldAtPortTypes)}";
            default:
                if (offer.tradeIn <= 0)
                    return $"{offer.Cost} CR";
                return offer.NetPrice >= 0
                    ? $"{offer.NetPrice} CR ({offer.Cost} - {offer.tradeIn} trade-in)"
                    : $"+{-offer.NetPrice} CR ({offer.Cost} - {offer.tradeIn} trade-in)";
        }
    }

    private static string SlotName(UpgradeSlot slot) => slot switch
    {
        UpgradeSlot.Cargo => "Cargo Hold",
        UpgradeSlot.MiningLaser => "Mining Laser",
        UpgradeSlot.Tractor => "Tractor Beam",
        UpgradeSlot.Thrusters => "Thrusters",
        UpgradeSlot.Hyperdrive => "Hyperdrive",
        UpgradeSlot.FuelTank => "Fuel Tank",
        _ => slot.ToString(),
    };

    /// <summary>Buys and installs an upgrade for the docked ship (the old part is traded in).</summary>
    public void BuyUpgrade(UpgradeDefinition upgrade)
    {
        if (upgrade == null)
            return;
        if (port.BuyUpgrade(CurrentShip, upgrade) == UpgradePurchaseResult.Installed)
        {
            RefreshUpgrades();
            RefreshList(); // capacity may have changed
            AfterTrade();
        }
    }

    /// <summary>Installs a salvaged part from the hold (free; the old part is traded in).</summary>
    public void InstallSalvage(string instanceId)
    {
        if (port.InstallSalvage(CurrentShip, instanceId))
        {
            RefreshUpgrades();
            RefreshList(); // the part left the hold
            AfterTrade();
        }
    }

    // ---------------------------------------------------------------- Repairs page

    /// <summary>Rebuilds the Repairs list: the hull and each part, with condition and what a repair costs.</summary>
    public void RefreshRepairs()
    {
        if (repairsContentParent == null)
            return;
        ClearRows(repairsContentParent);

        GameObject template = buyItemPrefab != null ? buyItemPrefab : soldItemPrefab;
        Ship current = CurrentShip;
        bool anythingToRepair = false;
        if (current != null && template != null && PortOffers(SpacePortDefinition.PortServices.Refuel))
        {
            (int units, int cost) = port.RefuelQuote(current);
            GameObject row = Instantiate(template, repairsContentParent);
            row.name = "Refuel";
            Button button = RowButton(row);
            button.onClick.AddListener(Refuel);
            button.interactable = units > 0;
            int fuel = Mathf.FloorToInt(current.Fuel), max = Mathf.FloorToInt(current.FuelMax);
            string value = fuel >= max ? "Tank full"
                : units > 0 ? (fuel + units >= max ? $"Fill up: {units} for {cost} CR" : $"{units} fuel for {cost} CR (all you can afford)")
                : "No credits for fuel";
            SetRowText(row, $"Fuel ({fuel}/{max})", value);
            SetRowIcon(row, fuelIcon);
        }
        if (current != null && template != null && PortOffers(SpacePortDefinition.PortServices.Repair))
        {
            foreach (RepairQuote quote in port.RepairQuotes(current))
            {
                GameObject row = Instantiate(template, repairsContentParent);
                row.name = quote.target.isHull ? "Repair hull" : $"Repair {quote.target.slot}";
                RepairTarget target = quote.target;
                Button button = RowButton(row);
                button.onClick.AddListener(() => RepairOne(target));
                button.interactable = quote.NeedsRepair;
                anythingToRepair |= quote.NeedsRepair;

                string name = quote.target.isHull ? "Hull" : $"{SlotName(quote.target.slot)}: {quote.part.DisplayName}";
                SetRowText(row, $"{name} ({quote.condition:P0})", RepairValueText(quote, current.Credits));
                SetRowIcon(row, quote.target.isHull ? hullIcon : SlotIcon(quote.target.slot));
            }
        }
        if (repairAllButton != null)
            repairAllButton.interactable = anythingToRepair;
    }

    private static string RepairValueText(RepairQuote quote, int credits)
    {
        if (!quote.NeedsRepair)
            return "Good as new";
        int full = Mathf.CeilToInt(quote.MissingPercent - 1e-4f);
        if (credits >= quote.FullCost)
            return $"Repair {full}% for {quote.FullCost} CR";
        int affordable = quote.AffordablePercent(credits);
        return affordable > 0
            ? $"Repair {affordable}% for {quote.CostFor(affordable)} CR (all you can afford)"
            : $"{quote.FullCost} CR to repair";
    }

    /// <summary>Fills the tank as far as the crew can afford (step 16b).</summary>
    public void Refuel()
    {
        if (port.Refuel(CurrentShip))
            AfterTrade();
        RefreshRepairs();
    }

    /// <summary>The Repairs tab also holds the fuel row, so it shows at ports with either service.</summary>
    private bool HasServicePage =>
        PortOffers(SpacePortDefinition.PortServices.Repair) || PortOffers(SpacePortDefinition.PortServices.Refuel);

    /// <summary>Repairs one line as far as the crew can afford.</summary>
    public void RepairOne(RepairTarget target)
    {
        RepairResult result = port.Repair(CurrentShip, target);
        if (result == RepairResult.Repaired || result == RepairResult.PartlyRepaired)
            AfterTrade();
        RefreshRepairs();
    }

    /// <summary>Repairs the hull, then each part, until done or out of credits. Hook a Repair All button here.</summary>
    public void RepairAll()
    {
        RepairResult result = port.RepairAll(CurrentShip);
        if (result == RepairResult.Repaired || result == RepairResult.PartlyRepaired)
            AfterTrade();
        RefreshRepairs();
    }

    // ---------------------------------------------------------------- Economy tick

    /// <summary>While docked, NPC trades, production and events move prices: refresh after every tick.</summary>
    private void SubscribeToEconomy()
    {
        EconomySimulation economy = Session != null ? Session.Economy : null;
        if (economy == subscribedEconomy)
            return;
        UnsubscribeFromEconomy();
        subscribedEconomy = economy;
        if (economy == null)
            return;
        economy.Ticked += OnEconomyTicked;
        economy.EventStarted += OnMarketEventChanged;
        economy.EventEnded += OnMarketEventChanged;
    }

    private void UnsubscribeFromEconomy()
    {
        if (subscribedEconomy == null)
            return;
        subscribedEconomy.Ticked -= OnEconomyTicked;
        subscribedEconomy.EventStarted -= OnMarketEventChanged;
        subscribedEconomy.EventEnded -= OnMarketEventChanged;
        subscribedEconomy = null;
    }

    private void OnDestroy() => UnsubscribeFromEconomy();

    private bool MenuOpen => menuPanel != null && menuPanel.activeInHierarchy;

    private void OnEconomyTicked(double now)
    {
        if (!MenuOpen)
            return;
        UpdateSellPrices(); // also renames items that just perished
        UpdateBuyPrices();
        UpdateEventBanner();
    }

    private void OnMarketEventChanged(MarketEventDefinition _)
    {
        if (MenuOpen)
            UpdateEventBanner();
    }

    private void UpdateEventBanner()
    {
        if (marketEventText == null)
            return;
        EconomySimulation economy = Session != null ? Session.Economy : null;
        List<MarketEventDefinition> active= economy != null ? economy.ActiveEventsAt(CurrentPort) : new List<MarketEventDefinition>();
        marketEventText.gameObject.SetActive(active.Count > 0);
        if (active.Count == 0)
            return;
        var lines = new List<string>();
        foreach (MarketEventDefinition e in active)
            lines.Add(string.IsNullOrEmpty(e.description) ? e.displayName : $"<b>{e.displayName}</b>: {e.description}");
        marketEventText.text = string.Join("\n", lines);
    }

    // ---------------------------------------------------------------- Deliveries page

    private DeliveryService Deliveries => Session != null ? Session.Deliveries : null;

    private bool HasDeliveriesTab =>
        PortOffers(SpacePortDefinition.PortServices.Deliveries) || arrivals.Count > 0 ||
        (CurrentShip != null && Deliveries != null && Deliveries.IsCarrying(CurrentShip.Id));

    /// <summary>The port calls this on landing with the passengers who just arrived; the menu opens on them.</summary>
    public void ShowArrivals(List<DeliveryResult> results)
    {
        arrivals.Clear();
        if (results != null)
            arrivals.AddRange(results);
    }

    /// <summary>Rebuilds the Deliveries page: who just arrived, who is aboard, and this port's board.</summary>
    public void RefreshDeliveries()
    {
        UpdateArrivalsBanner();
        if (deliveriesContentParent == null)
            return;
        ClearRows(deliveriesContentParent);
        carryingRows.Clear();

        GameObject template = buyItemPrefab != null ? buyItemPrefab : soldItemPrefab;
        Ship current = CurrentShip;
        DeliveryService deliveries = Deliveries;
        if (current == null || deliveries == null || template == null)
            return;

        foreach (DeliveryState s in deliveries.Carrying(current.Id))
        {
            GameObject row = Instantiate(template, deliveriesContentParent);
            row.name = $"Aboard {s.instanceId}";
            RowButton(row).interactable = false;
            SetRowIcon(row, passengerIcon);
            carryingRows[s] = row;
            UpdateCarryingRow(row, s);
        }

        List<DeliveryOffer> offers = deliveries.BoardOffers(CurrentPort);
        foreach (DeliveryOffer offer in offers)
        {
            GameObject row = Instantiate(template, deliveriesContentParent);
            row.name = $"Offer {offer.delivery.Id}";
            DeliveryOffer chosen = offer;
            Button button = RowButton(row);
            button.onClick.AddListener(() => AcceptDelivery(chosen));
            bool fits = current.CanFit(offer.delivery.item);
            button.interactable = fits;
            string name = string.IsNullOrWhiteSpace(offer.delivery.passengerName) ? offer.delivery.item.itemName : offer.delivery.passengerName;
            string reward = offer.delivery.Bonus > 0 ? $"{offer.delivery.baseReward} CR (+{offer.delivery.Bonus} if quick)" : $"{offer.delivery.baseReward} CR";
            SetRowText(row, $"Take {name} to {deliveries.PortName(offer.destination.Id)}", fits ? reward : "No room in the hold");
            SetRowIcon(row, offer.delivery.item.icon != null ? offer.delivery.item.icon : passengerIcon);
        }

        if (carryingRows.Count == 0 && offers.Count == 0)
        {
            GameObject row = Instantiate(template, deliveriesContentParent);
            row.name = "No deliveries";
            RowButton(row).interactable = false;
            SetRowText(row, "No passengers waiting here right now", "");
        }
    }

    private void UpdateArrivalsBanner()
    {
        if (deliveryBanner == null)
            return;
        deliveryBanner.gameObject.SetActive(arrivals.Count > 0);
        var lines = new List<string>();
        foreach (DeliveryResult r in arrivals)
        {
            string pay = r.bonus > 0 ? $"+{r.reward} CR, +{r.bonus} CR bonus" : $"+{r.reward} CR";
            lines.Add(string.IsNullOrEmpty(r.thanks) ? $"<b>{r.name}</b> is here! {pay}" : $"<b>{r.name}</b>: \"{r.thanks}\" {pay}");
        }
        deliveryBanner.text = string.Join("\n", lines);
    }

    private void UpdateCarryingRow(GameObject row, DeliveryState s)
    {
        DeliveryService deliveries = Deliveries;
        double left = s.bonusUntil - Session.Clock.Now;
        string value = s.bonusReward > 0 && left > 0
            ? $"Bonus {(int)left / 60}:{(int)left % 60:00} left"
            : $"{s.baseReward} CR on arrival";
        SetRowText(row, $"{deliveries.NameOf(s)} → {deliveries.PortName(s.destinationPortId)}", value);
    }

    /// <summary>Takes a passenger from the board aboard (if there's room).</summary>
    public void AcceptDelivery(DeliveryOffer offer)
    {
        Ship current = CurrentShip;
        DeliveryService deliveries = Deliveries;
        if (current == null || deliveries == null)
            return;
        DeliveryAcceptResult result = deliveries.Accept(current, offer, current.SystemId, Session.Clock.Now, out _);
        if (result == DeliveryAcceptResult.NoRoom)
            Say(DialogTriggers.CargoBayFull);
        if (result == DeliveryAcceptResult.Accepted)
        {
            AfterTrade();
            Session.RequestAutosave("delivery accepted");
        }
        RefreshDeliveries();
        SelectFirst();
    }

    // ---------------------------------------------------------------- Goals page

    /// <summary>What the last hand-in on this visit added (shown on the board until launch).</summary>
    private string lastHandIn = "";
    /// <summary>The goal whose details the board shows at a port that isn't its drop-off.</summary>
    private string selectedGoalId = "";
    /// <summary>The list row of the goal the board explains, so the highlight can stay on it.</summary>
    private GameObject chosenGoalRow;

    private GoalService Goals => Session != null ? Session.Goals : null;

    /// <summary>Rebuilds the Goals page: the board, then a hand-in row per cargo item if a goal takes them here.</summary>
    public void RefreshGoals()
    {
        UpdateGoalBoard();
        if (goalsContentParent == null)
            return;
        ClearRows(goalsContentParent);
        GameObject template = buyItemPrefab != null ? buyItemPrefab : soldItemPrefab;
        Ship current = CurrentShip;
        GoalService goals = Goals;
        if (current == null || goals == null || template == null)
            return;

        GoalState here = goals.GoalAt(CurrentPortId);
        if (here == null)
        {
            chosenGoalRow = null;
            foreach (GoalState g in goals.Showing())
            {
                GoalTemplateDefinition t = goals.Template(g);
                GameObject row = Instantiate(template, goalsContentParent);
                row.name = $"Goal {g.goalId}";
                string goalId = g.goalId;
                RowButton(row).onClick.AddListener(() => SelectGoal(goalId));
                string where = t != null ? GoalService.DropoffNames(t) : g.systemId;
                bool chosen = goalId == SelectedGoal(goals)?.goalId;
                if (chosen)
                    chosenGoalRow = row;
                SetRowText(row, $"{(chosen ? "> " : "")}{GoalService.Title(t, g)}: {where}", GoalStatusText(goals, g));
                SetRowIcon(row, goalIcon);
            }
            if (goalsContentParent.childCount == 0)
                AddInfoRow(template, "No community goals running right now");
            return;
        }

        var accepted = new List<GoalHandIn>();
        var rows = new List<(GameObject row, GoalHandIn quote)>();
        foreach (ItemInstance item in current.State.cargo)
        {
            GoalHandIn quote = Session.QuoteHandIn(current, CurrentPort, item);
            if (quote.Accepted)
                accepted.Add(quote);
            GameObject row = Instantiate(template, goalsContentParent);
            row.name = $"Hand in {item.itemId} [{item.ShortId}]";
            rows.Add((row, quote));
        }
        if (accepted.Count > 1)
        {
            GameObject all = Instantiate(template, goalsContentParent);
            all.name = "Hand in all";
            all.transform.SetAsFirstSibling();
            RowButton(all).onClick.AddListener(HandInAll);
            int points = 0, credits = 0;
            foreach (GoalHandIn q in accepted)
            {
                points += q.points;
                credits += q.credits;
            }
            SetRowText(all, $"Hand in all ({accepted.Count})", $"+{points} pts · {credits} CR");
            SetRowIcon(all, goalIcon);
        }
        foreach ((GameObject row, GoalHandIn quote) in rows)
        {
            string name = Session.Items.NameOf(quote.item);
            Button button = RowButton(row);
            button.interactable = quote.Accepted;
            if (quote.Accepted)
            {
                string instanceId = quote.item.instanceId;
                button.onClick.AddListener(() => HandInItem(instanceId));
            }
            SetRowText(row, quote.Accepted ? $"Hand in {name}" : name, quote.Accepted ? $"+{quote.points} pts · {quote.credits} CR" : RefusalText(quote.refusal));
            SetRowIcon(row, Session.Items.IconOf(quote.item));
        }
        if (rows.Count == 0)
            AddInfoRow(template, "Your hold is empty. Bring items the goal needs!");
    }

    /// <summary>
    /// The Crew page: badges from community goals, and every engine trail. Owned trails can be
    /// fitted free here when the port has a paint shop (the Cosmetics service); locked ones say
    /// which goal unlocks them.
    /// </summary>
    public void RefreshCrew()
    {
        Ship current = CurrentShip;
        if (current == null)
            return;
        if (crewBadgesText != null)
            crewBadgesText.text = BadgesText(current.State);
        if (crewContentParent == null)
            return;
        ClearRows(crewContentParent);
        GameObject template = buyItemPrefab != null ? buyItemPrefab : soldItemPrefab;
        if (template == null)
            return;

        bool paintShop = PortOffers(SpacePortDefinition.PortServices.Cosmetics);
        AddTrailRow(template, current, null, paintShop);
        foreach (CosmeticDefinition c in Session.Content.All<CosmeticDefinition>())
            if (c != null && c.kind == CosmeticKind.Trail)
                AddTrailRow(template, current, c, paintShop);
    }

    private void AddTrailRow(GameObject template, Ship current, CosmeticDefinition trail, bool paintShop)
    {
        string id = trail != null ? trail.Id : "";
        bool owned = CrewRewards.Owns(current.State, id);
        bool fitted = (current.State.trailId ?? "") == id;
        GameObject row = Instantiate(template, crewContentParent);
        row.name = $"Trail {(trail != null ? id : "standard")}";
        Button button = RowButton(row);
        button.interactable = owned && paintShop && !fitted;
        if (button.interactable)
            button.onClick.AddListener(() => FitTrail(id));

        string value;
        if (fitted)
            value = "On your ship";
        else if (!owned)
        {
            GoalTemplateDefinition goal = Session.GoalUnlocking(trail);
            value = goal != null ? $"Help \"{goal.title}\" to unlock" : "Locked";
        }
        else
            value = paintShop ? "Fit for free" : "Fit at a paint shop";
        string name = trail != null ? $"{trail.displayName} trail" : "Standard flame";
        SetRowText(row, owned ? name : $"<alpha=#80>{name}", value);
        SetRowIcon(row, trailIcon != null ? trailIcon : thrustersIcon);
        if (row.TryGetComponent(out ListRow listRow))
            listRow.SetIconColor(trail == null ? Color.white : owned ? trail.flame : Color.Lerp(trail.flame, Color.gray, 0.7f));
    }

    /// <summary>Fits an owned engine trail (Crew page row). Free at ports with a paint shop.</summary>
    public void FitTrail(string cosmeticId)
    {
        if (!Session.FitTrail(CurrentShip, CurrentPort, cosmeticId))
            return;
        RefreshCrew();
        SelectFirst();
    }

    private string BadgesText(ShipState crew)
    {
        var text = new System.Text.StringBuilder($"<b>{crew.name}'s badges</b>");
        if (crew.badges.Count == 0)
            return text.Append("\nNo badges yet. Help a community goal to earn your first one!").ToString();
        for (int i = crew.badges.Count - 1; i >= 0; i--)
        {
            Badge b = crew.badges[i];
            Session.Content.TryGet(b.templateId, out GoalTemplateDefinition t);
            Session.Content.TryGet(b.systemId, out SolarSystemDefinition system);
            string colour = t != null && t.cosmetic != null ? ColorUtility.ToHtmlStringRGB(t.cosmetic.flame) : "FFD966";
            string title = t != null && !string.IsNullOrWhiteSpace(t.title) ? t.title : b.templateId;
            string where = system != null && !string.IsNullOrEmpty(system.displayName) ? $" · {system.displayName}" : "";
            string when = DateTimeOffset.FromUnixTimeSeconds((long)b.earnedAtUtc).ToLocalTime().ToString("MMM d");
            text.Append($"\n<color=#{colour}>•</color> {title}{where} <alpha=#B0>· {when}</alpha>");
        }
        return text.ToString();
    }

    /// <summary>The goal the board explains away from its drop-off: the one picked, else the first.</summary>
    private GoalState SelectedGoal(GoalService goals)
    {
        List<GoalState> showing = goals.Showing();
        GoalState picked = showing.Find(g => g.goalId == selectedGoalId);
        return picked ?? (showing.Count > 0 ? showing[0] : null);
    }

    /// <summary>Shows this goal's details on the board (a goal row was picked) and keeps the highlight on its row.</summary>
    public void SelectGoal(string goalId)
    {
        selectedGoalId = goalId ?? "";
        RefreshGoals();
        if (eventSystem != null && chosenGoalRow != null)
            eventSystem.SetSelectedGameObject(chosenGoalRow);
        else
            SelectFirst();
    }

    private void AddInfoRow(GameObject template, string text)
    {
        GameObject row = Instantiate(template, goalsContentParent);
        row.name = "Info";
        RowButton(row).interactable = false;
        SetRowText(row, text, "");
    }

    private static string RefusalText(GoalRefusal refusal) => refusal switch
    {
        GoalRefusal.BoughtHere => "Bought here, so it can't count",
        GoalRefusal.NotFromHere => "Must be collected in this system",
        GoalRefusal.OnDelivery => "On a delivery",
        GoalRefusal.NotRare => "Only rarer finds count",
        _ => "Not needed for this goal",
    };

    private static string GoalStatusText(GoalService goals, GoalState g) =>
        g.status == GoalStatus.Met
            ? "Done! Thank you!"
            : $"{Mathf.RoundToInt(g.Progress * 100f)}% · {GoalService.FormatTime(goals.SecondsLeft(g))} left";

    /// <summary>The board text: the goal handed in here in full, or a line per goal running elsewhere.</summary>
    private void UpdateGoalBoard()
    {
        if (goalBoardText == null)
            return;
        GoalService goals = Goals;
        if (goals == null)
        {
            goalBoardText.text = "";
            return;
        }
        GoalState here = goals.GoalAt(CurrentPortId);
        GoalState shown = here ?? SelectedGoal(goals);
        if (shown == null)
        {
            goalBoardText.text = "<b>Community goals</b>\nNew goals start soon.";
            return;
        }
        var top = new List<string>();
        foreach (GoalContribution c in GoalService.TopCrews(shown, 3))
            top.Add($"{(c.IsNpc ? c.npcName : Session.ShipName(c.shipId))} {c.points}");
        string text = Session.Brief(shown).FullText();
        if (here == null)
            text = "<i>No goal takes items at this port. Pick a goal below to read about it.</i>\n" + text;
        if (top.Count > 0)
            text += $"\nTop crews: {string.Join(", ", top)}";
        Ship current = CurrentShip;
        GoalContribution mine = current != null ? shown.contributions.Find(c => c.shipId == current.Id) : null;
        if (mine != null && shown.status == GoalStatus.Active)
            text += $"\nYour crew: {mine.points} pts. Bonus if it's met: {GoalService.Bonus(goals.Template(shown), mine.points):N0} CR";
        string trip = Session.TripEstimate(current, shown);
        if (!string.IsNullOrEmpty(trip))
            text += $"\n{trip}";
        if (!string.IsNullOrEmpty(lastHandIn))
            text += $"\n<color=#7fe3c4>{lastHandIn}</color>";
        string perk = CurrentPort != null ? Session.PerkLine(CurrentPort.system) : "";
        if (perk.Length > 0)
            text = $"<color=#7fe3c4>Thank-you perk here: {perk}</color>\n" + text;
        goalBoardText.text = text;
    }

    /// <summary>Hands one cargo item in to the goal at this port.</summary>
    public void HandInItem(string instanceId)
    {
        if (HandIn(instanceId, out GoalHandIn done))
            AfterHandIn(done.points, done.credits, 1);
    }

    /// <summary>Hands in every cargo item the goal at this port takes.</summary>
    public void HandInAll()
    {
        Ship current = CurrentShip;
        if (current == null)
            return;
        int points = 0, credits = 0, count = 0;
        foreach (ItemInstance item in current.State.cargo.ToArray())
            if (HandIn(item.instanceId, out GoalHandIn done))
            {
                points += done.points;
                credits += done.credits;
                count++;
            }
        if (count > 0)
            AfterHandIn(points, credits, count);
    }

    private bool HandIn(string instanceId, out GoalHandIn done)
    {
        done = default;
        Ship current = CurrentShip;
        if (current == null || Session == null)
            return false;
        done = Session.HandIn(current, CurrentPort, instanceId);
        if (!done.Accepted)
            return false;
        if (sellButtons.TryGetValue(instanceId, out GameObject sellRow))
        {
            if (sellRow != null)
                Destroy(sellRow);
            sellButtons.Remove(instanceId);
        }
        return true;
    }

    private void AfterHandIn(int points, int credits, int count)
    {
        lastHandIn = $"Thank you! {(count == 1 ? "1 item" : $"{count} items")}: +{points} pts, +{credits} CR";
        Say(DialogTriggers.GoalHandedIn, ("points", points.ToString()), ("credits", credits.ToString("N0")));
        AfterTrade();
        RefreshGoals();
        SelectFirst();
        Session.RequestAutosave("goal hand-in");
    }

    // ---------------------------------------------------------------- Shared

    private void AfterTrade()
    {
        UpdateSellPrices();
        UpdateBuyPrices();
        UpdateSellControls();
        RefreshCredits();
        UpdateCargoText();
    }

    /// <summary>A gamepad never gets stranded: if the selected row was sold or removed, pick the first one again.</summary>
    private void Update()
    {
        if (MenuOpen && page == Page.Deliveries && Time.unscaledTime >= nextCountdownRefresh)
        {
            nextCountdownRefresh = Time.unscaledTime + 0.5f;
            foreach (KeyValuePair<DeliveryState, GameObject> pair in carryingRows)
                if (pair.Value != null)
                    UpdateCarryingRow(pair.Value, pair.Key);
        }
        if (MenuOpen && page == Page.Goals && Time.unscaledTime >= nextCountdownRefresh)
        {
            nextCountdownRefresh = Time.unscaledTime + 1f;
            UpdateGoalBoard();
        }
        if (MenuOpen && eventSystem != null)
        {
            GameObject selected = eventSystem.currentSelectedGameObject;
            if (selected == null || !selected.activeInHierarchy)
                SelectFirst();
        }
    }

    /// <summary>The row's button (its ListRow adds one the first time).</summary>
    private static Button RowButton(GameObject row)
    {
        if (row.TryGetComponent(out ListRow listRow))
            return listRow.Button;
        Debug.LogError($"[Port] Row template '{row.name}' has no ListRow component; add one to its root and wire its texts.", row);
        return row.TryGetComponent(out Button button) ? button : row.AddComponent<Button>();
    }

    /// <summary>Writes the row's name and value texts (through its ListRow).</summary>
    private static void SetRowText(GameObject row, string name, string value)
    {
        if (row.TryGetComponent(out ListRow listRow))
            listRow.SetText(name, value);
    }

    private void RefreshCredits()
    {
        if (currentPlayerCredits != null)
            currentPlayerCredits.UpdateCredits();
    }
}
