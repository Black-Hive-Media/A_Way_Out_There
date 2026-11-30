using UnityEngine;

/// <summary>
/// A ship body (a row of ship_hulls.csv): seats, base hold and the parts it comes with. Starting
/// parts are installed on a new game, and into any empty slot when a save is loaded; their
/// trade-in basis is the part's list cost.
/// </summary>
[CreateAssetMenu(fileName = "hull_new", menuName = "Content/Ship Hull")]
public class ShipHullDefinition : ContentDefinition
{
    public string displayName;

    [Range(1, 2)] public int crewSeats = 2;

    [Tooltip("Cargo units before any Cargo upgrade.")]
    [Min(0)] public int baseCargoUnits = 3;

    [Min(0)] public float baseFuel = 100f;

    [Min(1)] public float baseHullHp = 100f;

    [Tooltip("Parts the hull comes with, at most one per slot.")]
    public UpgradeDefinition[] startingParts = new UpgradeDefinition[0];

    /// <summary>The starting part for a slot, or null.</summary>
    public UpgradeDefinition StartingPart(UpgradeSlot slot)
    {
        if (startingParts == null)
            return null;
        foreach (UpgradeDefinition part in startingParts)
            if (part != null && part.slot == slot)
                return part;
        return null;
    }
}
