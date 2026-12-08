using UnityEngine;

/// <summary>
/// How much Wear one kind of mishap does (a row of wear_rules.csv): bumping an asteroid, bumping
/// floating debris, or overheating the tractor beam. Wear lowers Condition; nothing is ever destroyed.
/// </summary>
[CreateAssetMenu(fileName = "wear_new", menuName = "Content/Wear Rule")]
public class WearRuleDefinition : ContentDefinition
{
    public enum Source
    {
        AsteroidBump,
        DebrisImpact,
        TractorOverheat,
    }

    /// <summary>Which part takes the part wear.</summary>
    public enum PartTarget
    {
        None,
        /// <summary>One of the installed Mining Laser, Tractor or Thrusters parts, picked at random.</summary>
        RandomPart,
        /// <summary>The part in Slot.</summary>
        Slot,
    }

    public enum Scale
    {
        /// <summary>Wear × (impact speed − Min Impact Speed). Slower bumps do nothing.</summary>
        ImpactSpeed,
        /// <summary>Wear once per event.</summary>
        PerEvent,
    }

    public Source source;

    [Tooltip("Hull condition lost, in percent, per unit of scale.")]
    [Min(0)] public float hullWear;

    [Tooltip("Part condition lost, in percent, per unit of scale (before the part's damage resistance).")]
    [Min(0)] public float partWear;

    public PartTarget partTarget = PartTarget.None;

    [Tooltip("The part worn when Part Target is Slot.")]
    public UpgradeSlot slot = UpgradeSlot.Tractor;

    public Scale scalesWith = Scale.ImpactSpeed;

    [Tooltip("Bumps slower than this (units per second) cause no wear.")]
    [Min(0)] public float minImpactSpeed = 3f;

    /// <summary>How many units of wear an event of this strength is (0 = none).</summary>
    public float ScaleFor(float impactSpeed) =>
        scalesWith == Scale.PerEvent ? 1f : Mathf.Max(0f, impactSpeed - minImpactSpeed);
}
