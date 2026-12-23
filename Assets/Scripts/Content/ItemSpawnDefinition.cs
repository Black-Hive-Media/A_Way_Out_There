using UnityEngine;

/// <summary>
/// One spawn rule (a row of item_spawns.csv): in this system, this source can give this item,
/// with this weight among the source's other rules.
/// </summary>
[CreateAssetMenu(fileName = "spn_new", menuName = "Content/Item Spawn")]
public class ItemSpawnDefinition : ContentDefinition
{
    /// <summary>Where an item comes from. Asteroid sources match AsteroidHandler.AsteriodSize.</summary>
    public enum Source
    {
        DebrisField,
        AsteroidTiny,
        AsteroidSmall,
        AsteroidMedium,
        AsteroidLarge,
    }

    public SolarSystemDefinition system;
    public CollectibleItem item;
    public Source source = Source.DebrisField;

    [Tooltip("Relative chance among this system and source's rules (higher = more common).")]
    [Min(1)] public int weight = 10;

    [Tooltip("Lowest Mining Laser tier that can get this drop from an asteroid (1 = any). Whether a rock can be cut at all is the laser's max_asteroid_size.")]
    [Min(1)] public int minLaserTier = 1;

    [Tooltip("Optional: this rule only spawns while this community goal is running (cleanup junk, step 15).")]
    public GoalTemplateDefinition goal;

    public static Source ForAsteroid(AsteroidHandler.AsteriodSize size) => size switch
    {
        AsteroidHandler.AsteriodSize.TinyAsteroids => Source.AsteroidTiny,
        AsteroidHandler.AsteriodSize.SmallAsteroids => Source.AsteroidSmall,
        AsteroidHandler.AsteriodSize.MediumAsteroids => Source.AsteroidMedium,
        _ => Source.AsteroidLarge,
    };
}
