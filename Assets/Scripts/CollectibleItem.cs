using UnityEngine;

public abstract class CollectibleItem : ContentDefinition//ShipItem
{
    public enum MovementStyle { HeavyDrift, UnstableTumble, OrganicBob, StableStatic, ErraticThruster, Anomalous }

    // Inside your ShipItem ScriptableObject:
    public MovementStyle movementStyle;
    public float driftSpeed = 1f;
    public float rotationSpeed = 20f;
    public float jitterIntensity = 0.5f;

    [Header("Basic Info")]
    public string itemName;
    [TextArea] public string description;
    public GameObject visualPrefab;
    public SolarSystemDefinition foundInSystem;

    [Header("Trade Info")]
    [Range(5, 400)]
    public int baseValue;
    public SpacePortDefinition targetSpacePort;

    [Tooltip("Price floor in credits: a port always pays at least this. 0 = Economy Settings' Min Price Rate × base value.")]
    [Min(0)] public int minPrice;
    [Tooltip("Price ceiling in credits. 0 = Economy Settings' Max Price Rate × base value.")]
    [Min(0)] public int maxPrice;
    [Tooltip("Largest price move per economy tick, in credits (step 7). 0 = Economy Settings' Max Price Step Rate × base value.")]
    [Min(0)] public int maxPriceStep;

    [Header("Perishing")]
    [Tooltip("Sim seconds after it's acquired that it goes off and becomes Perished Item. 0 = never.")]
    [Min(0)] public float perishSeconds;
    [Tooltip("The low-value item it becomes when it perishes (e.g. Expired Medicine). Needed for it to perish.")]
    public CollectibleItem perishedItem;

    public bool Perishes => perishSeconds > 0 && perishedItem != null;

    [Header("Ship Cargo Info")]
    [Range(1,5)]
    public int cargoUnitsRequired;

    [Header("Hud Info")]
    public GameObject prefabForHud;

    [Header("Art")]
    [Tooltip("This item's own look in space, drawn on its visual's body sprite. Empty = the visual's sprite.")]
    public Sprite worldSprite;
    [Tooltip("This item's picture in the cargo HUD, drawn on its HUD icon. Empty = the HUD prefab's picture.")]
    public Sprite icon;

    /// <summary>ItemCategories id of this kind of item (each subclass sets its own).</summary>
    public virtual string CategoryId => "";
}