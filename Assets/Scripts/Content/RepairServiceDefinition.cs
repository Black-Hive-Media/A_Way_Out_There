using UnityEngine;

/// <summary>
/// Repair prices at one kind of port (a row of repair_services.csv). Repair cost per percent =
/// list value × Economy Settings' Repair Rate ÷ 100 × this multiplier.
/// </summary>
[CreateAssetMenu(fileName = "rep_new", menuName = "Content/Repair Service")]
public class RepairServiceDefinition : ContentDefinition
{
    public SpacePortDefinition.PortType portType;

    [Tooltip("Multiplies repair prices at this kind of port (1 = standard).")]
    [Min(0)] public float multiplier = 1f;
}
