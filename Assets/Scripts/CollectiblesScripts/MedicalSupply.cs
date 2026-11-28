using UnityEngine;

// 2. Medical Supplies
[CreateAssetMenu(menuName = "Items/Medical")]
public class MedicalSupply : CollectibleItem
{
    public bool isPerishable;
    public override string CategoryId => ItemCategories.Medical;
}
