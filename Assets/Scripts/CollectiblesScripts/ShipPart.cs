using UnityEngine;

// 4. Random Ship Parts
[CreateAssetMenu(menuName = "Items/ShipPart")]
public class ShipPart : CollectibleItem
{
    public string compatibleEngineType;

    [Tooltip("The part this becomes when a crew installs it at a port with the Upgrade service. Empty = sell only.")]
    public UpgradeDefinition installsAs;
    public override string CategoryId => ItemCategories.ShipPart;
}
