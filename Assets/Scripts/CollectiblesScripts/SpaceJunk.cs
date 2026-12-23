using UnityEngine;

// 6. Space Junk (step 15): wreckage that floats in a system while a cleanup goal runs there.
[CreateAssetMenu(menuName = "Items/SpaceJunk")]
public class SpaceJunk : CollectibleItem
{
    public override string CategoryId => ItemCategories.SpaceJunk;
}
