using UnityEngine;

public enum CosmeticKind
{
    /// <summary>Recolours the ship's engine flame and thruster puffs.</summary>
    Trail,
}

/// <summary>
/// A look for a ship that changes nothing about how it flies (step 15d). Crews unlock them by
/// helping community goals and fit them free at ports with the Cosmetics service. Imported from
/// cosmetics.csv.
/// </summary>
[CreateAssetMenu(fileName = "cos_new", menuName = "Content/Cosmetic")]
public class CosmeticDefinition : ContentDefinition
{
    public CosmeticKind kind = CosmeticKind.Trail;
    public string displayName;

    [Tooltip("The engine flame's colour.")]
    public Color flame = Color.white;
    [Tooltip("The colour the flame fades to at the end of its life.")]
    public Color fade = Color.gray;
}
