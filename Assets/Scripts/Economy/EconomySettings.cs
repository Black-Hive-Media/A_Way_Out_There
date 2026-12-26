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
    [Tooltip("Sim seconds between economy ticks.")]
    [Min(0.1f)] public float tickSeconds = 10f;

    [Tooltip("Most ticks run in one frame when the game falls behind (a hitch). The rest run on later frames.")]
    [Min(1)] public int maxTicksPerFrame = 5;

    [Tooltip("Distance between two systems = their map distance × this, for NPC travel time.")]
    [Min(0)] public float systemDistanceScale = 100f;

    [Header("Repairs and salvage")]
    [Tooltip("Fully repairing a part or hull from 0% costs this share of its list value (before the port's multiplier).")]
    [Range(0, 2)] public float repairRate = 0.3f;

    [Tooltip("Trade-in basis of an installed salvaged part, as a share of its list cost (nothing was paid for it).")]
    [Range(0, 1)] public float salvageBasisRate = 0.3f;

    [Header("Fuel and jumps (step 16b)")]
    [Tooltip("Fuel a Jump Ring jump uses per unit of map distance (fuel_per_jump).")]
    [Min(0)] public float fuelPerJumpUnit = 2f;

    [Tooltip("Credits a port charges for one unit of fuel.")]
    [Min(0)] public float fuelPrice = 1f;

    [Tooltip("Share of its tank a ship always keeps: it can't give or sell fuel below this (fuel_min_reserve).")]
    [Range(0, 1)] public float fuelMinReserve = 0.15f;

    [Tooltip("NPC traders sell fuel to crews at the port fuel price times this. They never buy fuel.")]
    [Min(1)] public float npcFuelMarkup = 1.5f;

    [Header("Community goals (step 15)")]
    [Tooltip("How many community goals run at once (2 or 3), each in a different system.")]
    [Range(2, 3)] public int activeGoals = 2;
    [Tooltip("Every running goal's deadline is at least this many minutes from every other.")]
    [Min(0)] public float goalStaggerMinutes = 30f;
    [Tooltip("A goal met early shows its success story for this many minutes, then frees its slot.")]
    [Min(0)] public float goalShowcaseMinutes = 10f;
    [Tooltip("A met goal's system perk (cheaper repairs, fuel...) lasts this many real hours.")]
    [Min(0)] public float goalPerkHours = 2f;

    [Header("Codex")]
    [Tooltip("Credits a crew gets for the first find of an item or variant in the universe.")]
    [Min(0)] public int codexFirstFindBonus = 25;
    [Tooltip("While a goal runs, its drop-off ports pay this many times the price for the goal's items, so NPC traders bring some.")]
    [Min(1)] public float goalDemandMultiplier = 1.5f;

    [Header("NPC traders")]
    [Tooltip("Most NPC traders in the whole universe.")]
    [Min(0)] public int maxNpcsTotal = 24;

    [Tooltip("Most NPC traders in one system, visible or simulated.")]
    [Min(0)] public int maxNpcsPerSystem = 6;

    [Tooltip("NPC wallet cap; earnings above it are dropped. Archetypes can set their own.")]
    [Min(0)] public int npcMaxCredits = 5000;

    [Tooltip("Most units of one item an NPC buys or sells in one visit.")]
    [Min(1)] public int npcMaxUnitsPerTrade = 6;

    [Tooltip("Most of a port's stock of an item an NPC buys in one visit (leaves goods for players).")]
    [Range(0, 1)] public float npcMaxShareOfStock = 0.25f;

    [Tooltip("Sim seconds before the same NPC trades at the same port again.")]
    [Min(0)] public float npcPortCooldown = 120f;

    [Tooltip("An NPC won't buy or sell below this profit over cost. Archetypes can set their own.")]
    [Range(0, 2)] public float npcMinProfitMargin = 0.15f;

    [Tooltip("After carrying an item this long (sim seconds), an NPC sells it at any price instead of hoarding it.")]
    [Min(0)] public float npcMaxHoldSeconds = 600f;

    [Tooltip("Shortest NPC trip in sim seconds, even between ports that are very close.")]
    [Min(0)] public float npcMinTravelSeconds = 15f;

    /// <summary>Settings with the starting values, for tests and when no asset is found.</summary>
    public static EconomySettings CreateDefaults()
    {
        var settings = CreateInstance<EconomySettings>();
        settings.name = DefaultId + " (built-in defaults)";
        settings.hideFlags = HideFlags.DontSave;
        return settings;
    }
}
