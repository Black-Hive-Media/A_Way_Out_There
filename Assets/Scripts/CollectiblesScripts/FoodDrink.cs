using UnityEngine;

// 7. Food and Drink (step 15c): groceries and treats. Fresh food can perish into Spoiled Food.
[CreateAssetMenu(menuName = "Items/FoodDrink")]
public class FoodDrink : CollectibleItem
{
    public override string CategoryId => ItemCategories.FoodDrink;
}
