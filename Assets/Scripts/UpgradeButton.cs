using UnityEngine;
using TMPro;

/// <summary>
/// Old one-button-per-slot store button (before the generated Upgrades list in step 8). Still works:
/// it offers the lowest tier in its slot that the port sells and the ship can buy next, found by id
/// and prerequisite. Removed once the Upgrades list is confirmed.
/// </summary>
public class UpgradeButton : MonoBehaviour
{
    [Tooltip("Old: upgrade tiers for this button. Ignored now; tiers come from the content database.")]
    public UpgradeDefinition[] myUpgrade;

    private TextMeshProUGUI textObj;

    [Tooltip("Old upgrade type; picks the slot this button sells.")]
    public UpgradeDefinition.UpgradeType upgradeType;

    private UpgradeSlot Slot => InstalledUpgrade.SlotFor(upgradeType);

    private void OnEnable()
    {
        if (textObj == null)
            textObj = GetComponentInChildren<TextMeshProUGUI>();
        RefreshLabel();
    }

    public void RefreshLabel()
    {
        if (textObj == null)
            return;
        UpgradeOffer? next = FindNext();
        textObj.text = next.HasValue ? $"{next.Value.upgrade.DisplayName} - {next.Value.NetPrice} CR" : "Fully upgraded";
    }

    public void OnClick()
    {
        UpgradeOffer? next = FindNext();
        if (next.HasValue)
        {
            StoreManager.Instance.AttemptPurchase(next.Value.upgrade);
            RefreshLabel();
        }
        else if (AI_Manager.Instance != null)
        {
            AI_Manager.Instance.TriggerMessage("AlreadyOwnAllUpgrades");
        }
    }

    private UpgradeOffer? FindNext()
    {
        if (StoreManager.Instance == null)
            return null;
        foreach (UpgradeOffer offer in StoreManager.Instance.CurrentOffers())
            if (offer.upgrade.slot == Slot && offer.state == UpgradeOfferState.Available)
                return offer;
        return null;
    }
}
