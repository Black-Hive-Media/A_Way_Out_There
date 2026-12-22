using UnityEngine;

/// <summary>
/// The minimap's geometry (step 16a), free of Unity objects so tests can check it: world positions
/// to map positions, and edge arrows for things out of range.
/// </summary>
public static class MinimapMath
{
    /// <summary>
    /// A world position as a map position: `centre` maps to (0, 0), and `worldRange` world units
    /// map to `mapHalfSize` (the map's half width and height, so a square map keeps its scale).
    /// </summary>
    public static Vector2 ToMap(Vector2 world, Vector2 centre, float worldRange, Vector2 mapHalfSize)
    {
        float scale = worldRange > 0f ? Mathf.Min(mapHalfSize.x, mapHalfSize.y) / worldRange : 0f;
        return (world - centre) * scale;
    }

    /// <summary>True when a map position fits inside the map, `inset` in from its edge.</summary>
    public static bool Inside(Vector2 mapPos, Vector2 mapHalfSize, float inset = 0f) =>
        Mathf.Abs(mapPos.x) <= mapHalfSize.x - inset && Mathf.Abs(mapPos.y) <= mapHalfSize.y - inset;

    /// <summary>
    /// Where an edge arrow sits for a map position outside the map: on the edge, `inset` in, along the
    /// line from the centre. The angle (degrees, 0 = right) is the way the arrow points.
    /// </summary>
    public static Vector2 EdgePoint(Vector2 mapPos, Vector2 mapHalfSize, float inset, out float angle)
    {
        angle = Mathf.Atan2(mapPos.y, mapPos.x) * Mathf.Rad2Deg;
        Vector2 half = new Vector2(Mathf.Max(0f, mapHalfSize.x - inset), Mathf.Max(0f, mapHalfSize.y - inset));
        if (mapPos == Vector2.zero)
            return Vector2.zero;
        float sx = mapPos.x != 0f ? half.x / Mathf.Abs(mapPos.x) : float.PositiveInfinity;
        float sy = mapPos.y != 0f ? half.y / Mathf.Abs(mapPos.y) : float.PositiveInfinity;
        return mapPos * Mathf.Min(sx, sy);
    }
}
