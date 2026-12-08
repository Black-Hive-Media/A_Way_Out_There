using UnityEngine;

/// <summary>
/// A delivery contract for Living Cargo (a row of deliveries.csv): who rides, where they go and
/// what it pays. Found contracts start when a crew picks the passenger up in space; Board contracts
/// are offered on the Deliveries tab of ports in the origin system. Deliveries never fail: the
/// base reward is always paid on arrival, and the bonus if the crew arrives inside the window.
/// </summary>
[CreateAssetMenu(fileName = "dlv_new", menuName = "Content/Delivery")]
public class DeliveryDefinition : ContentDefinition
{
    public enum Source
    {
        /// <summary>Starts when the passenger is picked up floating in space.</summary>
        Found,
        /// <summary>Offered on a port's Deliveries tab.</summary>
        Board,
    }

    public const float DefaultBonusWindowSeconds = 180f;

    [Tooltip("The Living Cargo item that rides (person, cat, outlaw...).")]
    public CollectibleItem item;
    [Tooltip("Found: where the passenger floats. Board: whose ports offer it. Empty = anywhere.")]
    public SolarSystemDefinition originSystem;
    public Source source = Source.Found;

    [Tooltip("Where they're going. Leave empty to use any port of Destination Port Type instead.")]
    public SpacePortDefinition destinationPort;
    [Tooltip("Used when Destination Port is empty: any other port of this type in the origin system.")]
    public bool anyPortOfType;
    public SpacePortDefinition.PortType destinationPortType;

    [Min(0)] public int baseReward = 100;
    [Tooltip("Extra credits for arriving inside the bonus window. 0 = half the base reward.")]
    [Min(0)] public int bonusReward;
    [Tooltip("Sim seconds from pickup to earn the bonus. 0 = no bonus.")]
    [Min(0)] public float bonusWindowSeconds = DefaultBonusWindowSeconds;
    [Tooltip("The passenger's name for this contract. Empty = the item's passenger name.")]
    public string passengerName = "";
    [Tooltip("Which passenger_lines.csv rows this passenger says (psg_cat...).")]
    public string dialogKey = "";

    /// <summary>The bonus paid inside the window (half the base when not set).</summary>
    public int Bonus => bonusWindowSeconds <= 0f ? 0 : bonusReward > 0 ? bonusReward : baseReward / 2;
}
