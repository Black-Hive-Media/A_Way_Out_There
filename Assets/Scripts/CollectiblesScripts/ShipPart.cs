using UnityEngine;

// 4. Random Ship Parts
[CreateAssetMenu(menuName = "Items/ShipPart")]
public class ShipPart : CollectibleItem
{
    public string compatibleEngineType;
    public override string CategoryId => ItemCategories.ShipPart;
}
