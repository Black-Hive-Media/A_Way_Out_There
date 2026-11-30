using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
public class SpacePortUI : MonoBehaviour
{
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private Transform contentParent;
    [SerializeField] private GameObject soldItemPrefab;
    [SerializeField] private PlayerCredits currentPlayerCredits;
    [SerializeField] private GameObject gameCam;
    [Tooltip("Fallback ship when none is docked. Empty = the only ship in the scene.")]
    [SerializeField] private Ship ship;
    [Tooltip("Sell all cargo automatically 2 seconds after docking (the old behaviour). Off = sell with the item buttons or a Sell All button.")]
    [SerializeField] private bool autoSellOnDock = false;
    public Animator animator;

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

    [Header("Market events")]
    [Tooltip("Optional: shows the market events running at this port (hidden when there are none).")]
    [SerializeField] private TMPro.TextMeshProUGUI marketEventText;

    private EconomySimulation subscribedEconomy;

    private enum Page { Sell, Upgrades, Buy }
    private Page page = Page.Sell;

    /// <summary>The sell row for each cargo instance, by instanceId.</summary>
    private readonly Dictionary<string, GameObject> sellButtons = new Dictionary<string, GameObject>();
    /// <summary>The market row for each item, by itemId.</summary>
    private readonly Dictionary<string, GameObject> buyButtons = new Dictionary<string, GameObject>();
    private int upgradeRowCount;

    /// <summary>The ship at the port (one ship for now; several is step 11).</summary>
    private Ship CurrentShip
    {
        get
        {
            Ship docked = SpacePortManager.Instance != null ? SpacePortManager.Instance.DockedShip : null;
            if (docked != null)
                return docked;
            ship = Ship.Resolve(this, ship);
            return ship;
        }
    }

    private static SpacePortDefinition CurrentPort => SpacePortManager.Instance != null ? SpacePortManager.Instance.Port : null;
    private static string CurrentPortId => CurrentPort != null ? CurrentPort.Id : "";
    private static MarketService Markets => GameSession.Current != null ? GameSession.Current.Markets : null;

    private static bool PortOffers(SpacePortDefinition.PortServices service) =>
        CurrentPort != null && (CurrentPort.services & service) != 0;

    public void OpenMenu()
    {
        menuPanel.SetActive(true);
        //Swap Cameras:
        gameCam.SetActive(false);

        if (buyTab != null)
            buyTab.gameObject.SetActive(PortOffers(SpacePortDefinition.PortServices.Buy));
        if (upgradesTab != null)
            upgradesTab.gameObject.SetActive(PortOffers(SpacePortDefinition.PortServices.Upgrade));

        RefreshList();
        RefreshMarket();
        ShowSellPage();
        SubscribeToEconomy();
        UpdateEventBanner();
        GameSession.Autosave("dock");

        if (autoSellOnDock)
            StartCoroutine(sellAll());
    }

    /// <summary>Shows the item list and Sell All. Hook the Sell tab here.</summary>
    public void ShowSellPage() => ShowPage(Page.Sell);

    /// <summary>Shows the upgrade buttons. Hook the Upgrades tab here.</summary>
    public void ShowUpgradesPage() => ShowPage(Page.Upgrades);

    /// <summary>Shows what the port sells. Hook the Buy tab here.</summary>
    public void ShowBuyPage() => ShowPage(Page.Buy);

    private void ShowPage(Page newPage)
    {
        if (newPage == Page.Buy && !PortOffers(SpacePortDefinition.PortServices.Buy))
            newPage = Page.Sell;
        if (newPage == Page.Upgrades && !PortOffers(SpacePortDefinition.PortServices.Upgrade))
            newPage = Page.Sell;
        page = newPage;

        foreach (GameObject go in sellPage)
            if (go != null) go.SetActive(page == Page.Sell);
        foreach (GameObject go in buyPage)
            if (go != null) go.SetActive(page == Page.Buy);
        foreach (GameObject go in upgradesPage)
            if (go != null) go.SetActive(page == Page.Upgrades); // enabling an UpgradeButton refreshes its price text
        if (sellTab != null) sellTab.interactable = page != Page.Sell;
        if (upgradesTab != null) upgradesTab.interactable = page != Page.Upgrades;
        if (buyTab != null) buyTab.interactable = page != Page.Buy;

        if (page == Page.Buy)
            RefreshMarket();
        if (page == Page.Upgrades)
            RefreshUpgrades();
        UpdateSellControls();
    }

    /// <summary>Greys out Sell All and shows the empty messages.</summary>
    private void UpdateSellControls()
    {
        Ship current = CurrentShip;
        bool hasCargo = current != null && current.State.cargo.Count > 0;
        if (sellAllButton != null)
            sellAllButton.interactable = hasCargo;
        if (emptyCargoMessage != null)
            emptyCargoMessage.SetActive(page == Page.Sell && !hasCargo);
        if (emptyMarketMessage != null)
            emptyMarketMessage.SetActive(page == Page.Buy && buyButtons.Count == 0);
        if (emptyUpgradesMessage != null)
            emptyUpgradesMessage.SetActive(page == Page.Upgrades && upgradesContentParent != null && upgradeRowCount == 0);
    }

    public void CloseMenu()
    {

        //call animation
        animator.Play("leaving");

        StartCoroutine(LeavePort());


    }

    IEnumerator LeavePort()
    {
        yield return new WaitForSeconds(5f);
        gameCam.SetActive(true);
        menuPanel.SetActive(false);
    }

    // ---------------------------------------------------------------- Sell page

    public void RefreshList()
    {
        // 1. Clear existing UI items
        foreach (Transform child in contentParent) Destroy(child.gameObject);
        sellButtons.Clear();

        // 2. Spawn a button for every individual item in cargo
        Ship current = CurrentShip;
        if (current == null)
            return;

        foreach (ItemInstance item in current.State.cargo)
        {
            GameObject btnObj = Instantiate(soldItemPrefab, contentParent);
            btnObj.name = $"Sell {item.itemId} [{item.ShortId}]";

            // 3. Hook up the click event, keyed by the instance (not its position in the list)
            Button button = EnsureButton(btnObj);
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
            string itemName = definition != null ? definition.itemName : item.itemId;
            if (MarketService.IsBuyback(portId, item))
                itemName += " (bought here)";
            string value = definition == null ? "?" :
                markets != null ? $"{markets.QuoteSale(portId, item)} CR" : $"{definition.baseValue} CR";
            SetRowText(row, itemName, value);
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
            AI_Manager.Instance.TriggerMessage("ItemSold");
            AfterTrade();
        }
    }

    /// <summary>Sells everything in the docked ship's cargo, one unit at a time (each unit pays a little less). Hook a Sell All button here.</summary>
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
            AI_Manager.Instance.TriggerMessage("ItemSold");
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
        foreach (Transform child in buyContentParent) Destroy(child.gameObject);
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
            Button button = EnsureButton(row);
            CollectibleItem item = listing.item;
            button.onClick.AddListener(() => BuyItem(item));
            buyButtons[item.Id] = row;
            UpdateBuyRow(row, listing);
        }
        UpdateSellControls();
    }

    private static void UpdateBuyRow(GameObject row, MarketListing listing)
    {
        string name = listing.InStock ? $"{listing.item.itemName} ({listing.stock} in stock)" : $"{listing.item.itemName} (sold out)";
        SetRowText(row, name, $"{listing.price} CR");
        Button button = row.GetComponent<Button>();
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

        GameSession session = GameSession.Current;
        BuyResult result = markets.Buy(current, CurrentPortId, item, session != null ? session.CurrentSystemId : "", out _);
        switch (result)
        {
            case BuyResult.Bought:
                AI_Manager.Instance.TriggerMessage("PurchaseSuccess");
                RefreshList(); // the new item can be sold back from the Sell page
                AfterTrade();
                GameSession.Autosave("purchase");
                break;
            case BuyResult.NotEnoughCredits:
                AI_Manager.Instance.TriggerMessage("InsufficientFunds");
                break;
            case BuyResult.NoRoom:
                AI_Manager.Instance.TriggerMessage("CargoBayUpgradeNeeded");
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
        foreach (Transform child in upgradesContentParent) Destroy(child.gameObject);
        upgradeRowCount = 0;

        StoreManager store = StoreManager.Instance;
        GameObject template = upgradeRowPrefab != null ? upgradeRowPrefab : buyItemPrefab != null ? buyItemPrefab : soldItemPrefab;
        if (store == null || template == null || !PortOffers(SpacePortDefinition.PortServices.Upgrade))
        {
            UpdateSellControls();
            return;
        }

        foreach (UpgradeOffer offer in store.CurrentOffers())
        {
            GameObject row = Instantiate(template, upgradesContentParent);
            row.name = $"Upgrade {offer.upgrade.Id}";
            Button button = EnsureButton(row);
            UpgradeDefinition upgrade = offer.upgrade;
            button.onClick.AddListener(() => BuyUpgrade(upgrade));
            button.interactable = offer.state == UpgradeOfferState.Available;
            SetRowText(row, $"{SlotName(upgrade.slot)}: {upgrade.DisplayName}", UpgradeValueText(offer));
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
        if (StoreManager.Instance == null || upgrade == null)
            return;
        if (StoreManager.Instance.AttemptPurchase(upgrade) == UpgradePurchaseResult.Installed)
        {
            RefreshUpgrades();
            RefreshList(); // capacity may have changed
            AfterTrade();
        }
    }

    // ---------------------------------------------------------------- Economy tick

    /// <summary>While docked, NPC trades, production and events move prices: refresh after every tick.</summary>
    private void SubscribeToEconomy()
    {
        EconomySimulation economy = GameSession.Current != null ? GameSession.Current.Economy : null;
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
        EconomySimulation economy = GameSession.Current != null ? GameSession.Current.Economy : null;
        List<MarketEventDefinition> active = economy != null ? economy.ActiveEventsAt(CurrentPort) : new List<MarketEventDefinition>();
        marketEventText.gameObject.SetActive(active.Count > 0);
        if (active.Count == 0)
            return;
        var lines = new List<string>();
        foreach (MarketEventDefinition e in active)
            lines.Add(string.IsNullOrEmpty(e.description) ? e.displayName : $"<b>{e.displayName}</b>: {e.description}");
        marketEventText.text = string.Join("\n", lines);
    }

    // ---------------------------------------------------------------- Shared

    private void AfterTrade()
    {
        UpdateSellPrices();
        UpdateBuyPrices();
        UpdateSellControls();
        RefreshCredits();
    }

    private static Button EnsureButton(GameObject row)
    {
        Button button = row.GetComponent<Button>();
        if (button == null)
        {
            button = row.AddComponent<Button>();
            button.targetGraphic = row.GetComponentInChildren<Graphic>();
        }
        return button;
    }

    /// <summary>The template has a "Name" and a "Value" text; else its first text gets "name - value".</summary>
    private static void SetRowText(GameObject row, string name, string value)
    {
        SetText(row, "Name", name, out bool hasName);
        SetText(row, "Value", value, out bool hasValue);
        if (!hasName && !hasValue)
        {
            var tmp = row.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            if (tmp != null)
                tmp.text = $"{name} - {value}";
        }
    }

    /// <summary>Sets the TextMeshPro on the child called childName (or its children).</summary>
    private static void SetText(GameObject root, string childName, string text, out bool found)
    {
        found = false;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name != childName)
                continue;
            var tmp = t.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (tmp == null)
                continue;
            tmp.text = text;
            found = true;
            return;
        }
    }

    private void RefreshCredits()
    {
        if (currentPlayerCredits != null)
            currentPlayerCredits.UpdateCredits();
    }
}
