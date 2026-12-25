using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A ship part that can be installed in one slot (a row of upgrades.csv): what it does is its
/// list of stats (UpgradeStat, see StatKeys).
/// One part per slot per ship; the installed copy is an InstalledUpgrade in the save.
/// </summary>
[CreateAssetMenu(fileName = "upg_new", menuName = "Content/Upgrade")]
public class UpgradeDefinition : ContentDefinition
{
    public string upgradeName;
    [TextArea] public string description;

    public UpgradeSlot slot;
    [Tooltip("1 = the starting part. The store shows the tiers above what's installed.")]
    [Min(1)] public int tier = 1;

    [Tooltip("List price. For a hull's starting part, its value for trade-in.")]
    [Min(0)] public int cost;

    [Tooltip("Sold at ports. Off for parts that only come from salvage (installed from the hold).")]
    public bool forSale = true;

    [Tooltip("Must be installed (or a higher tier in its slot) before this can be bought. Empty = none.")]
    public UpgradeDefinition prerequisite;

    [Tooltip("Sold at Upgrade ports in systems with one of these industries. Empty = every Upgrade port.")]
    public IndustryDefinition[] soldInIndustries = new IndustryDefinition[0];

    [Tooltip("Sold only at Upgrade ports of these types (Shipyard...). Empty = any port type.")]
    public SpacePortDefinition.PortType[] soldAtPortTypes = new SpacePortDefinition.PortType[0];

    [Tooltip("Share of the trade-in basis refunded when this part is replaced (× its condition).")]
    [Range(0, 1)] public float tradeInRate = 0.6f;

    [Tooltip("Cuts damage taken by this part (step 9).")]
    [Range(0, 1)] public float damageResistance = 0f;

    [Tooltip("Performance at 0% condition. Stats scale from this up to 100% with condition.")]
    [Range(0, 1)] public float performanceFloor = 0.85f;

    public List<UpgradeStat> stats = new List<UpgradeStat>();

    public string DisplayName => string.IsNullOrWhiteSpace(upgradeName) ? name : upgradeName;

    public bool HasStat(string key) => TryGetStat(key, out _);

    public bool TryGetStat(string key, out float value)
    {
        foreach (UpgradeStat s in stats)
            if (s != null && s.key == key)
            {
                value = s.value;
                return true;
            }
        value = 0f;
        return false;
    }

    /// <summary>
    /// The stat at this condition (0..1): base × (floor + (1 − floor) × condition). For stats where
    /// lower is better (heat, wobble) the base is divided by that factor instead, so wear still hurts.
    /// </summary>
    public float EffectiveStat(string key, float condition, float fallback)
    {
        if (!TryGetStat(key, out float value))
            return fallback;
        return UpgradeMath.Effective(value, performanceFloor, condition, StatKeys.LowerIsBetter(key));
    }

    /// <summary>
    /// Refund for this part when it's replaced: basis × trade-in rate × the port's multiplier ×
    /// condition. The rate never goes above 100% of the basis.
    /// </summary>
    public int TradeInValue(int tradeInBasis, float condition, float portMultiplier = 1f) =>
        UpgradeMath.TradeIn(tradeInBasis, Mathf.Min(1f, tradeInRate * Mathf.Max(0f, portMultiplier)), condition);

    /// <summary>True if a port of this type may sell it (empty list = any type).</summary>
    public bool IsSoldAtType(SpacePortDefinition.PortType type) =>
        soldAtPortTypes == null || soldAtPortTypes.Length == 0 || Array.IndexOf(soldAtPortTypes, type) >= 0;

    /// <summary>True if a system with these industries sells it (empty list = every Upgrade port).</summary>
    public bool IsSoldIn(SolarSystemDefinition system)
    {
        if (soldInIndustries == null || soldInIndustries.Length == 0)
            return true;
        if (system == null)
            return false;
        foreach (IndustryDefinition industry in soldInIndustries)
            if (industry != null && (industry == system.primaryIndustry || industry == system.secondaryIndustry))
                return true;
        return false;
    }
}

/// <summary>One number a part sets (save-free content: design table UpgradeStat).</summary>
[Serializable]
public class UpgradeStat
{
    [Tooltip("One of StatKeys (cargo_units, mining_speed...).")]
    public string key = "";
    public float value;

    public UpgradeStat() { }

    public UpgradeStat(string key, float value)
    {
        this.key = key;
        this.value = value;
    }
}

/// <summary>Stat keys parts can set, and the slot each belongs to.</summary>
public static class StatKeys
{
    // Cargo
    public const string CargoUnits = "cargo_units";
    // Mining laser
    public const string MiningSpeed = "mining_speed";
    public const string BeamWobble = "beam_wobble";
    public const string BonusYield = "bonus_yield";
    public const string MaxAsteroidSize = "max_asteroid_size";
    public const string BeamRange = "beam_range";
    // Tractor beam
    public const string TractorPullSpeed = "tractor_pull_speed";
    public const string BeamHeatRate = "beam_heat_rate";
    public const string TractorCoolRate = "tractor_cool_rate";
    // Thrusters
    public const string ThrustSpeed = "thrust_speed";
    public const string TurnSpeed = "turn_speed";
    // Hyperdrive (used by Jump Ring travel, step 16)
    public const string JumpRange = "jump_range";

    /// <summary>Every key, with the slot it belongs to.</summary>
    public static readonly IReadOnlyDictionary<string, UpgradeSlot> All = new Dictionary<string, UpgradeSlot>
    {
        { CargoUnits, UpgradeSlot.Cargo },
        { MiningSpeed, UpgradeSlot.MiningLaser },
        { BeamWobble, UpgradeSlot.MiningLaser },
        { BonusYield, UpgradeSlot.MiningLaser },
        { MaxAsteroidSize, UpgradeSlot.MiningLaser },
        { BeamRange, UpgradeSlot.MiningLaser },
        { TractorPullSpeed, UpgradeSlot.Tractor },
        { BeamHeatRate, UpgradeSlot.Tractor },
        { TractorCoolRate, UpgradeSlot.Tractor },
        { ThrustSpeed, UpgradeSlot.Thrusters },
        { TurnSpeed, UpgradeSlot.Thrusters },
        { JumpRange, UpgradeSlot.Hyperdrive },
    };

    /// <summary>Stats where a smaller number is better (wear makes them bigger).</summary>
    public static bool LowerIsBetter(string key) => key == BeamWobble || key == BeamHeatRate;

    /// <summary>Whole-number stats (rounded after condition scaling).</summary>
    public static bool IsWhole(string key) => key == CargoUnits || key == MaxAsteroidSize;
}

/// <summary>Formulas from the design's "Upgrades, damage and repairs" section.</summary>
public static class UpgradeMath
{
    private const double FloorTolerance = 1e-4; // so 1000 × 0.6 × 0.8 is 480, not 479

    /// <summary>trade_in = basis × rate × condition, rounded down.</summary>
    public static int TradeIn(int basis, float rate, float condition)
    {
        if (basis <= 0)
            return 0;
        double value = (double)basis * Mathf.Clamp01(rate) * Mathf.Clamp01(condition);
        return Math.Max(0, (int)Math.Floor(value + FloorTolerance));
    }

    /// <summary>base × (floor + (1 − floor) × condition); divided instead when lower is better.</summary>
    public static float Effective(float baseValue, float floor, float condition, bool lowerIsBetter)
    {
        float factor = Mathf.Clamp01(floor) + (1f - Mathf.Clamp01(floor)) * Mathf.Clamp01(condition);
        if (!lowerIsBetter)
            return baseValue * factor;
        return factor > 0f ? baseValue / factor : baseValue;
    }
}
