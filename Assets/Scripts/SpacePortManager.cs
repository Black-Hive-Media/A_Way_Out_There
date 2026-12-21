using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// One space port in the scene: docking (landing, doors, each ship's camera and dock menu; several
/// ships can be in the bay at once, step 11a), and the
/// port's upgrade store (what's on offer, buying with trade-in). One per port object, with its
/// SpacePortDefinition and the scene's GameSession assigned in the Inspector.
/// </summary>
public class SpacePortManager : MonoBehaviour
{
    [Header("Wiring")]
    [Tooltip("The scene's GameSession (markets, economy, autosave, content).")]
    [SerializeField, Required] private GameSession session;

    [Tooltip("Which space port this station is (Assets/Data/Content/Ports).")]
    [SerializeField, Required] private SpacePortDefinition port;

    [Tooltip("Old (before step 11a): the single follow camera. Each ship's own (ShipRig) is used now; remove once 11a is confirmed.")]
    public CinemachineCamera vcam;
    [Tooltip("Old (before step 11a): the single dock menu. Each ship's own (ShipRig) is used now; remove once 11a is confirmed.")]
    public SpacePortUI portUI;
    [Required] public Animator doorAnimator;

    [SerializeField] private float landingSpeed = 2f;
    [SerializeField] private float zDepthTarget = 5f;
    [Tooltip("Sideways space between ships parked in the bay at the same time.")]
    [SerializeField, Min(0f)] private float baySpacing = 3f;

    /// <summary>
    /// The ship can start the scene inside the port's trigger (fresh start, or a save made while
    /// docked); ignore triggers this soon after load so that doesn't count as docking.
    /// </summary>
    private const float IgnoreTriggersAfterLoadSeconds = 1f;

    /// <summary>Ships in the bay (landing, docked or launching), with the bay slot each one uses.</summary>
    private readonly Dictionary<Ship, int> bay = new Dictionary<Ship, int>();

    public SpacePortDefinition Port => port;
    public string PortId => port != null ? port.Id : "";
    public GameSession Session => session;

    /// <summary>True while this ship is in the bay (landing, docked or launching).</summary>
    public bool IsDocked(Ship ship) => ship != null && bay.ContainsKey(ship);

    private void Awake() => Wiring.Check(this);

    // ---------------------------------------------------------------- Docking

    /// <summary>Bay slot 0 is the middle; then right, left, further right...</summary>
    private float BayX(Ship ship)
    {
        int slot = bay.TryGetValue(ship, out int s) ? s : 0;
        int side = slot % 2 == 1 ? 1 : -1;
        return side * ((slot + 1) / 2) * baySpacing;
    }

    private int FreeSlot()
    {
        for (int slot = 0; ; slot++)
            if (!bay.ContainsValue(slot))
                return slot;
    }

    private void TakeControl(Ship ship)
    {
        ship.Input.SwitchCurrentActionMap("UI");
        ship.Systems.SetSystemActive(false, false);
    }

    /// <summary>Sends this ship back out to space. Its dock menu's Launch button calls this.</summary>
    public void Launch(Ship ship)
    {
        if (ship == null || !bay.ContainsKey(ship))
            return;
        StartCoroutine(LaunchShip(ship));
    }

    private IEnumerator LaunchShip(Ship ship)
    {
        Transform shipTransform = ship.transform;
        doorAnimator.Play("doors_open", 0);

        yield return new WaitForSeconds(3.5f);
        ship.HullRenderer.sortingOrder = 0;
        // Straight up out of the bay
        Vector3 targetPosition = new Vector3(BayX(ship), -29.4f, 0);

        while (Vector3.Distance(shipTransform.position, targetPosition) > 0.01f)
        {
            shipTransform.position = Vector3.MoveTowards(shipTransform.position, targetPosition, landingSpeed * Time.deltaTime);
            yield return null;
        }

        shipTransform.position = new Vector3(shipTransform.position.x, shipTransform.position.y, 0);
        ship.Rig.FollowCamera.Follow = shipTransform;
        ship.Input.SwitchCurrentActionMap("Player");
        bay.Remove(ship);
        PortControlSays(ship, DialogTriggers.PortFarewell);
        session.RequestAutosave("undock");
    }

    /// <summary>Port Control speaks to a crew in the port's personality (step 13a).</summary>
    private void PortControlSays(Ship ship, string trigger)
    {
        string name = string.IsNullOrWhiteSpace(port.displayName) ? port.name : port.displayName;
        ship.Hear(ship.Ask(SpeakerKind.PortControl, port.personalityKey, PortId), $"{name} Control", trigger, ("port", name));
    }

    private IEnumerator LandShip(Ship ship)
    {
        Transform shipTransform = ship.transform;
        CinemachineCamera follow = ship.Rig.FollowCamera;
        Vector3 targetPosition = new Vector3(BayX(ship), -32.48f, zDepthTarget);
        Vector3 camTargetPosition = new Vector3(0, -21, follow.transform.position.z);
        follow.Follow = null;

        Vector3 startPos = follow.transform.position;
        float elapsed = 0;
        while (elapsed < 2.0f)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, elapsed / 2.0f);
            follow.transform.position = Vector3.Lerp(startPos, camTargetPosition, t);
            yield return null;
        }

        while (Vector3.Distance(shipTransform.position, targetPosition) > 0.01f)
        {
            shipTransform.position = Vector3.MoveTowards(shipTransform.position, targetPosition, landingSpeed * Time.deltaTime);
            yield return null;
        }

        shipTransform.position = targetPosition;
        ship.HullRenderer.sortingOrder = -2; // behind the closing doors
        doorAnimator.Play("doors_close", 0);
        yield return new WaitForSecondsRealtime(5);
        SpacePortUI menu = ship.Rig.DockMenu;
        menu.ShowArrivals(session.CompleteDeliveries(ship, port));
        menu.OpenMenu(this);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // Only a ship's own hull collider docks (not its tractor beam trigger)
        if (!collision.TryGetComponent(out Ship ship))
            return;
        if (Time.timeSinceLevelLoad < IgnoreTriggersAfterLoadSeconds || bay.ContainsKey(ship))
            return;

        bay[ship] = FreeSlot();
        TakeControl(ship);
        PortControlSays(ship, DialogTriggers.PortWelcome);
        doorAnimator.Play("doors_open", 0);
        StartCoroutine(LandShip(ship));
    }

    // ---------------------------------------------------------------- Upgrade store

    /// <summary>The Upgrades list for a ship at this port (see UpgradeShop).</summary>
    public List<UpgradeOffer> CurrentOffers(Ship ship) =>
        ship != null ? UpgradeShop.Offers(session.Upgrades, port, UpgradeShop.LookupFor(ship)) : new List<UpgradeOffer>();

    // ---------------------------------------------------------------- Repairs and salvage

    private float RepairRate => session.Markets != null ? session.Markets.Settings.repairRate : 0.3f;
    private float SalvageBasisRate => session.Markets != null ? session.Markets.Settings.salvageBasisRate : 0.3f;

    /// <summary>The Repairs list for a ship here (hull, then parts).</summary>
    public List<RepairQuote> RepairQuotes(Ship ship) =>
        RepairShop.Quotes(ship, port, RepairRate, session.Content != null ? session.Content.All<RepairServiceDefinition>() : null);

    /// <summary>Repairs one thing as far as the ship can afford (AI line, autosave).</summary>
    public RepairResult Repair(Ship ship, RepairTarget target)
    {
        foreach (RepairQuote quote in RepairQuotes(ship))
            if (quote.target.Equals(target))
                return AfterRepair(ship, RepairShop.Repair(ship, quote, PortId, session.Universe.serviceLog, session.Clock.Now));
        return RepairResult.NothingToRepair;
    }

    /// <summary>Repairs the hull, then each part, until everything is fixed or the credits run out.</summary>
    public RepairResult RepairAll(Ship ship)
    {
        if (ship == null || !RepairShop.OffersRepairs(port))
            return RepairResult.NoRepairService;
        bool any = false, partly = false, broke = false;
        foreach (RepairQuote quote in RepairQuotes(ship))
        {
            if (!quote.NeedsRepair)
                continue;
            RepairResult r = RepairShop.Repair(ship, quote, PortId, session.Universe.serviceLog, session.Clock.Now);
            any |= r == RepairResult.Repaired || r == RepairResult.PartlyRepaired;
            partly |= r == RepairResult.PartlyRepaired;
            broke |= r == RepairResult.NotEnoughCredits;
        }
        RepairResult overall = !any ? (broke ? RepairResult.NotEnoughCredits : RepairResult.NothingToRepair)
            : (partly || broke ? RepairResult.PartlyRepaired : RepairResult.Repaired);
        return AfterRepair(ship, overall);
    }

    private RepairResult AfterRepair(Ship ship, RepairResult result)
    {
        switch (result)
        {
            case RepairResult.Repaired:
            case RepairResult.PartlyRepaired:
                ship.Say(DialogTriggers.RepairDone);
                session.RequestAutosave("repair");
                break;
            case RepairResult.NotEnoughCredits:
                ship.Say(DialogTriggers.InsufficientFunds);
                break;
        }
        return result;
    }

    /// <summary>Salvaged parts in a ship's hold that can be installed here.</summary>
    public List<UpgradeShop.SalvageOffer> SalvageOffers(Ship ship) => UpgradeShop.SalvageOffers(ship, port);

    /// <summary>Installs a salvaged part from the hold (free; the old part is traded in).</summary>
    public bool InstallSalvage(Ship ship, string instanceId)
    {
        ItemInstance item = UpgradeShop.InstallSalvage(ship, instanceId, port, SalvageBasisRate, session.Universe.serviceLog, session.Clock.Now, out _);
        if (item == null)
            return false;
        session.Record(LedgerEvent.Installed, item, fromShipId: ship.Id, portId: PortId);
        ship.Say(DialogTriggers.SalvageInstalled);
        session.RequestAutosave("install");
        return true;
    }

    /// <summary>Buys and installs a part for a ship here (trade-in, service log, AI line, autosave).</summary>
    public UpgradePurchaseResult BuyUpgrade(Ship ship, UpgradeDefinition upgrade)
    {
        if (ship == null || upgrade == null)
            return UpgradePurchaseResult.Invalid;

        UpgradePurchaseResult result = UpgradeShop.Purchase(ship, upgrade, port, session.Universe.serviceLog, session.Clock.Now);
        switch (result)
        {
            case UpgradePurchaseResult.Installed:
                // Cargo and laser upgrades say their own line (CargoUpgraded / LaserUpgraded);
                // a second message here would replace it before it's shown.
                if (upgrade.slot != UpgradeSlot.Cargo && upgrade.slot != UpgradeSlot.MiningLaser)
                    ship.Say(DialogTriggers.PurchaseSuccess);
                session.RequestAutosave("upgrade");
                break;
            case UpgradePurchaseResult.NotEnoughCredits:
                ship.Say(DialogTriggers.InsufficientFunds);
                break;
            case UpgradePurchaseResult.AlreadyInstalled:
            case UpgradePurchaseResult.AlreadyBetter:
                ship.Say(DialogTriggers.AlreadyOwnAllUpgrades);
                break;
            default:
                Debug.Log($"[Upgrades] Couldn't buy {upgrade.Id}: {result}.");
                break;
        }
        return result;
    }
}
