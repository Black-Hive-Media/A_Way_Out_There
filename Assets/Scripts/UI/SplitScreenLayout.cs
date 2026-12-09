using UnityEngine;

/// <summary>
/// Where each ship's view sits on screen (step 11a), as normalized camera rects. 1 ship: full
/// screen. 2: left and right halves. 3 or 4: quarters (with 3, the bottom-right quarter is empty).
/// </summary>
public static class SplitScreenLayout
{
    public const int MaxViews = 4;

    /// <summary>The view rect for the view at `index` (0-based) when `count` views are showing.</summary>
    public static Rect ViewRect(int index, int count)
    {
        if (count <= 1)
            return new Rect(0f, 0f, 1f, 1f);
        if (count == 2)
            return new Rect(index == 0 ? 0f : 0.5f, 0f, 0.5f, 1f);
        int col = index % 2;
        int row = index / 2; // row 0 is the top
        return new Rect(col * 0.5f, row == 0 ? 0.5f : 0f, 0.5f, 0.5f);
    }

    /// <summary>True when views are quarters (the HUD then skips Full mode).</summary>
    public static bool IsQuarter(int count) => count >= 3;
}
