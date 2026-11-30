using System.Collections.Generic;
using UnityEngine;

/// <summary>Buys upgrades for the docked ship (trade-in, install, service log). See UpgradeShop.</summary>
public class StoreManager : MonoBehaviour
{
    public static StoreManager Instance;

    [Tooltip("Fallback ship when none is docked. Empty = the only ship in the scene.")]
    [SerializeField] private Ship ship;

    private void Awake() => Instance = this;

    /// <summary>The ship being served: the one docked at the port, else the fallback.</summary>
    public Ship CurrentShip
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

    public static SpacePortDefinition CurrentPort => SpacePortManager.Instance != null ? SpacePortManager.Instance.Port : null;

    /// <summary>Every upgrade in the content database.</summary>
    public static List<UpgradeDefinition> AllUpgrades()
    {
        GameSession session = GameSession.Current;
        return session != null && session.Content != null ? session.Content.GetAll<UpgradeDefinition>() : new List<UpgradeDefinition>();
    }

    /// <summary>The Upgrades list for the current ship at the current port.</summary>
    public List<UpgradeOffer> CurrentOffers()
    {
        Ship buyer = CurrentShip;
        return buyer != null ? UpgradeShop.Offers(AllUpgrades(), CurrentPort, UpgradeShop.LookupFor(buyer)) : new List<UpgradeOffer>();
    }

    public UpgradePurchaseResult AttemptPurchase(UpgradeDefinition upgrade)
    {
        Ship buyer = CurrentShip;
        if (buyer == null || upgrade == null)
            return UpgradePurchaseResult.Invalid;

        GameSession session = GameSession.Current;
        UpgradePurchaseResult result = UpgradeShop.Purchase(buyer, upgrade, CurrentPort,
            session != null ? session.Universe.serviceLog : null, session != null ? session.Clock.Now : 0);

        AI_Manager ai = AI_Manager.Instance;
        switch (result)
        {
            case UpgradePurchaseResult.Installed:
                // Cargo and laser upgrades say their own line (CargoUpgraded / LaserUpgraded);
                // a second message here would replace it before it's shown.
                if (upgrade.slot != UpgradeSlot.Cargo && upgrade.slot != UpgradeSlot.MiningLaser && ai != null)
                    ai.TriggerMessage("PurchaseSuccess");
                GameSession.Autosave("upgrade");
                break;
            case UpgradePurchaseResult.NotEnoughCredits:
                if (ai != null)
                    ai.TriggerMessage("InsufficientFunds");
                break;
            case UpgradePurchaseResult.AlreadyInstalled:
            case UpgradePurchaseResult.AlreadyBetter:
                if (ai != null)
                    ai.TriggerMessage("AlreadyOwnAllUpgrades");
                break;
            default:
                Debug.Log($"[Upgrades] Couldn't buy {upgrade.Id}: {result}.");
                break;
        }
        return result;
    }
}
