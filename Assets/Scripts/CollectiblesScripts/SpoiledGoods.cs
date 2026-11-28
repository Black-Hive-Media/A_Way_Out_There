using UnityEngine;

// 5. What perishable goods become once they go off (Expired Medicine...). Low value, still sellable.
[CreateAssetMenu(menuName = "Items/SpoiledGoods")]
public class SpoiledGoods : CollectibleItem
{
    public override string CategoryId => ItemCategories.Spoiled;
}
