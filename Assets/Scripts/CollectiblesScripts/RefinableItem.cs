using UnityEngine;


// 1. Refinable Items
[CreateAssetMenu(menuName = "Items/Refinable")]
public class RefinableItem : CollectibleItem
{
    public float purityPercentage;
    public override string CategoryId => ItemCategories.Refinable;
}
