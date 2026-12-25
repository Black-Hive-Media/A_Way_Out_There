using UnityEngine;

// 8. Tech (step 15c): circuit boards, power cells and other gadgets.
[CreateAssetMenu(menuName = "Items/Tech")]
public class TechItem : CollectibleItem
{
    public override string CategoryId => ItemCategories.Tech;
}
