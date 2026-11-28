using UnityEngine;

/// <summary>
/// Global economy tuning (Docs/DataDesign.md, "Starting tuning numbers"). One asset, id eco_default.
/// These are first guesses to playtest. NPC caps join this asset with step 7.
/// </summary>
[CreateAssetMenu(fileName = "eco_default", menuName = "Content/Economy Settings")]
public class EconomySettings : ContentDefinition
{
    public const string DefaultId = "eco_default";

    [Header("Price")]
    [Tooltip("Price elasticity e: price = base × (stock ÷ target)^-e. 0.6: half the target stock ≈ 1.5× price, double ≈ 0.66×.")]
    [Min(0)] public float elasticity = 0.6f;

    [Tooltip("Gap between a port's buy and sell price: it sells at mid × (1 + spread) and buys at mid × (1 − spread).")]
    [Range(0, 0.5f)] public float spread = 0.10f;

    [Tooltip("Same-port resale pays at most purchase price × (1 − this).")]
    [Range(0, 1)] public float buybackDiscount = 0.15f;

    [Tooltip("Item price floor as a share of base value, for items with no Min Price of their own.")]
    [Min(0)] public float minPriceRate = 0.4f;

    [Tooltip("Item price ceiling as a share of base value, for items with no Max Price of their own.")]
    [Min(0)] public float maxPriceRate = 3f;

    [Tooltip("Largest move of a displayed price per tick, as a share of base value (used by the economy tick, step 7).")]
    [Min(0)] public float maxPriceStepRate = 0.05f;

    [Header("Stock")]
    [Tooltip("Target stock for an item a port has no demand row for.")]
    [Min(1)] public int defaultTargetStock = 20;

    [Tooltip("max_stock for demand rows that leave it empty: this × target stock.")]
    [Min(1)] public float maxStockMultiplier = 4f;

    [Header("Simulation")]
    [Tooltip("Sim seconds between economy ticks (step 7).")]
    [Min(0.1f)] public float tickSeconds = 10f;

    /// <summary>Settings with the starting values, for tests and when no asset is found.</summary>
    public static EconomySettings CreateDefaults()
    {
        var settings = CreateInstance<EconomySettings>();
        settings.name = DefaultId + " (built-in defaults)";
        settings.hideFlags = HideFlags.DontSave;
        return settings;
    }
}
