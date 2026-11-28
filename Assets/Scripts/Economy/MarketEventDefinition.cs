using UnityEngine;

/// <summary>
/// A market event (a row of market_events.csv), e.g. a festival doubling food demand in one
/// system. While active it multiplies price, production and consumption for matching ports and
/// items. The economy tick starts it at random (seeded) and ends it after its duration.
/// </summary>
[CreateAssetMenu(fileName = "evt_new", menuName = "Content/Market Event")]
public class MarketEventDefinition : ContentDefinition
{
    public string displayName;
    [TextArea] public string description;

    [Tooltip("The port it happens at. Empty = every port in System (or every port if System is empty too).")]
    public SpacePortDefinition port;
    [Tooltip("Used when Port is empty: every port in this system.")]
    public SolarSystemDefinition system;

    [Tooltip("The item it affects. Empty = every item in Category Id (or every item if that is empty too).")]
    public CollectibleItem item;
    [Tooltip("Used when Item is empty, e.g. cat_medical.")]
    public string categoryId = "";

    [Tooltip("Multiplies the price while active (2 = twice the price).")]
    [Min(0)] public float priceMultiplier = 1f;
    [Tooltip("Multiplies production while active.")]
    [Min(0)] public float productionMultiplier = 1f;
    [Tooltip("Multiplies consumption while active.")]
    [Min(0)] public float consumptionMultiplier = 1f;

    [Tooltip("How long it lasts, in sim seconds.")]
    [Min(1)] public float durationSeconds = 600f;
    [Tooltip("Chance it starts in one sim hour (0.5 = about every two hours). 0 = only started by hand.")]
    [Min(0)] public float chancePerHour = 0.5f;
    [Tooltip("Sim seconds after it ends before it can start again.")]
    [Min(0)] public float cooldownSeconds = 1800f;

    public bool AppliesTo(SpacePortDefinition atPort, CollectibleItem toItem)
    {
        if (atPort == null || toItem == null)
            return false;
        if (port != null ? port != atPort : system != null && atPort.system != system)
            return false;
        if (item != null)
            return item == toItem;
        return string.IsNullOrEmpty(categoryId) || categoryId == toItem.CategoryId;
    }
}
