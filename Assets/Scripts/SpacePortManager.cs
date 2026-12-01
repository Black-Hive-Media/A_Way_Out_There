using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// One space port in the scene: docking (landing, doors, camera), the ship docked here, and the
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

    [Required] public CinemachineCamera vcam;
    [Required] public SpacePortUI portUI;
    [Required] public Animator doorAnimator;

    [SerializeField] private float landingSpeed = 2f;
    [SerializeField] private float zDepthTarget = 5f;

    /// <summary>
    /// The ship can start the scene inside the port's trigger (fresh start, or a save made while
    /// docked); ignore triggers this soon after load so that doesn't count as docking.
    /// </summary>
    private const float IgnoreTriggersAfterLoadSeconds = 1f;

    /// <summary>The ship at this port, or null. One ship for now; several ships docking is step 11.</summary>
    public Ship DockedShip { get; private set; }

    public SpacePortDefinition Port => port;
    public string PortId => port != null ? port.Id : "";
    public GameSession Session => session;

    private void Awake() => Wiring.Check(this);

    // ---------------------------------------------------------------- Docking

    public void UITakeControl()
    {
        // Switches to the "UI" map and automatically disables the previous one
        DockedShip.Input.SwitchCurrentActionMap("UI");
        DockedShip.Systems.SetSystemActive(false, false);
    }

    public void PlayerTakeControl()
    {
        StopAllCoroutines();
        if (DockedShip != null)
            StartCoroutine(LaunchShip(DockedShip));
        portUI.CloseMenu();
    }

    private IEnumerator LaunchShip(Ship ship)
    {
        Transform shipTransform = ship.transform;
        doorAnimator.Play("doors_open", 0);

        yield return new WaitForSeconds(3.5f);
        ship.HullRenderer.sortingOrder = 0;
        // Straight up out of the bay
        Vector3 targetPosition = new Vector3(0, -29.4f, 0);

        while (Vector3.Distance(shipTransform.position, targetPosition) > 0.01f)
        {
            shipTransform.position = Vector3.MoveTowards(shipTransform.position, targetPosition, landingSpeed * Time.deltaTime);
            yield return null;
        }

        shipTransform.position = new Vector3(shipTransform.position.x, shipTransform.position.y, 0);
        vcam.Follow = shipTransform;
        ship.Input.SwitchCurrentActionMap("Player");
        session.RequestAutosave("undock");
    }

    private IEnumerator LandShip(Ship ship)
    {
        Transform shipTransform = ship.transform;
        Vector3 targetPosition = new Vector3(0, -32.48f, zDepthTarget);
        Vector3 camTargetPosition = new Vector3(0, -21, vcam.transform.position.z);
        vcam.Follow = null;

        Vector3 startPos = vcam.transform.position;
        float elapsed = 0;
        while (elapsed < 2.0f)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, elapsed / 2.0f);
            vcam.transform.position = Vector3.Lerp(startPos, camTargetPosition, t);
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
        portUI.OpenMenu();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // Only the ship's own hull collider docks (not its tractor beam trigger)
        if (!collision.TryGetComponent(out Ship ship))
            return;
        if (Time.timeSinceLevelLoad < IgnoreTriggersAfterLoadSeconds)
            return;

        DockedShip = ship;
        UITakeControl();
        doorAnimator.Play("doors_open", 0);
        StartCoroutine(LandShip(ship));
    }

    // ---------------------------------------------------------------- Upgrade store

    /// <summary>The Upgrades list for a ship at this port (see UpgradeShop).</summary>
    public List<UpgradeOffer> CurrentOffers(Ship ship) =>
        ship != null ? UpgradeShop.Offers(session.Upgrades, port, UpgradeShop.LookupFor(ship)) : new List<UpgradeOffer>();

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
                    ship.Say("PurchaseSuccess");
                session.RequestAutosave("upgrade");
                break;
            case UpgradePurchaseResult.NotEnoughCredits:
                ship.Say("InsufficientFunds");
                break;
            case UpgradePurchaseResult.AlreadyInstalled:
            case UpgradePurchaseResult.AlreadyBetter:
                ship.Say("AlreadyOwnAllUpgrades");
                break;
            default:
                Debug.Log($"[Upgrades] Couldn't buy {upgrade.Id}: {result}.");
                break;
        }
        return result;
    }
}
