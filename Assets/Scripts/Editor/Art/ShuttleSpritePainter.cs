using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Paints the Shuttle NPC ship (a space bus, nose up) into Assets/Art/NPCShips/npc_ship_shuttle.png
/// in the player ship's style: boxy rounded hull, thick dark-brown outlines, bevelled panels,
/// speckled weathering, a glowing green windscreen and hazard-striped wings.
/// Shapes are signed distance fields drawn back to front; each gets an outline, then its fill.
/// </summary>
public static class ShuttleSpritePainter
{
    public const string OutputPath = "Assets/Art/NPCShips/npc_ship_shuttle.png";
    private const int Size = 1024;
    private const float Outline = 13f;

    private static readonly Color Ink = Hex("2B2216");
    private static readonly Color Mustard = Hex("DDAA3C");
    private static readonly Color MustardDark = Hex("BE8B2E");
    private static readonly Color Cream = Hex("F0E2BE");
    private static readonly Color Tan = Hex("A8793A");
    private static readonly Color Metal = Hex("6A5B4C");
    private static readonly Color Green = Hex("3BE36B");
    private static readonly Color GreenDark = Hex("1E9F45");
    private static readonly Color Lamp = Hex("FFE9A6");
    private static readonly Color Hazard = Hex("F2C232");

    private delegate float Sdf(Vector2 p);
    private delegate Color Paint(Vector2 p, Color baseColor);

    private sealed class Shape
    {
        public Sdf sdf;
        public Color fill;
        public float outline = Outline;
        public float bevel = 10f;
        public bool speckled = true;
        public Paint pattern;
        public float glow;
        public Color glowColor;
    }

    [MenuItem("Tools/Art/Paint Shuttle Sprite")]
    public static void PaintMenu()
    {
        Run();
        Debug.Log($"[Art] Painted {OutputPath}.");
    }

    public static void Run()
    {
        List<Shape> shapes = Design();
        var pixels = new Color[Size * Size];
        float[] speckle = SpeckleMask(7);
        var light = new Vector2(-0.6f, -0.8f).normalized;

        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            var p = new Vector2(x + 0.5f, y + 0.5f);
            Color c = Color.clear;
            foreach (Shape s in shapes)
            {
                float d = s.sdf(p);
                if (s.glow > 0f && d > 0f && d < s.glow)
                {
                    float a = Mathf.Pow(1f - d / s.glow, 2f) * 0.55f;
                    c = Over(c, new Color(s.glowColor.r, s.glowColor.g, s.glowColor.b, a));
                }
                if (s.outline > 0f)
                {
                    float ca = Mathf.Clamp01(0.5f - (d - s.outline));
                    if (ca > 0f)
                        c = Over(c, new Color(Ink.r, Ink.g, Ink.b, ca));
                }
                float fa = Mathf.Clamp01(0.5f - d);
                if (fa <= 0f)
                    continue;
                Color f = s.pattern != null ? s.pattern(p, s.fill) : s.fill;
                if (s.bevel > 0f && -d < s.bevel)
                {
                    Vector2 n = Gradient(s.sdf, p);
                    float t = 1f - (-d / s.bevel);
                    float shade = Vector2.Dot(n, light) * 0.22f * t;
                    f = shade > 0 ? Color.Lerp(f, Color.white, shade) : Color.Lerp(f, Ink, -shade);
                }
                if (s.speckled && speckle[y * Size + x] > 0f)
                    f = Color.Lerp(f, Ink, 0.22f * speckle[y * Size + x]);
                f.a = fa;
                c = Over(c, f);
            }
            pixels[(Size - 1 - y) * Size + x] = c;
        }

        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(OutputPath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(OutputPath, ImportAssetOptions.ForceUpdate);
        ApplyImportSettings();
    }

    /// <summary>Same import settings as the other NPC ships: single sprite, 160 pixels per unit.</summary>
    private static void ApplyImportSettings()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(OutputPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 160f;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();
    }

    // ---------------------------------------------------------------- the design (pixels, y down)

    private static List<Shape> Design()
    {
        const float cx = Size / 2f;
        var shapes = new List<Shape>();
        void Add(Sdf sdf, Color fill, Action<Shape> tweak = null)
        {
            var s = new Shape { sdf = sdf, fill = fill };
            tweak?.Invoke(s);
            shapes.Add(s);
        }
        Sdf Box(float x0, float y0, float x1, float y1, float r) => p => RoundBox(p, x0, y0, x1, y1, r);
        Sdf Mirror(Sdf left) => p => Mathf.Min(left(p), left(new Vector2(2f * cx - p.x, p.y)));

        // Antenna with its tip light, behind the hull.
        Add(Box(cx - 9, 46, cx + 9, 120, 4), Metal, s => { s.bevel = 4; s.speckled = false; });
        Add(Box(cx - 34, 96, cx + 34, 132, 8), Tan, s => s.bevel = 6);
        Add(p => Circle(p, cx, 40, 13), Hex("FFB347"), s => { s.glow = 46; s.glowColor = Hex("FF9A3C"); s.speckled = false; s.bevel = 0; });

        // Rear thruster block and nozzles.
        Add(Box(cx - 150, 830, cx + 150, 930, 22), Tan);
        Add(Mirror(p => Circle(p, cx - 86, 912, 42)), Metal, s => s.bevel = 8);
        Add(Mirror(p => Circle(p, cx - 86, 914, 22)), Lamp,
            s => { s.glow = 60; s.glowColor = Hex("FFD15A"); s.speckled = false; s.bevel = 0; s.outline = 8; });

        // Stepped side pods and wings, like the player ship's.
        Add(Mirror(Box(cx - 330, 540, cx - 160, 660, 18)), Tan, s => s.pattern = HazardStripes(cx - 312, 618, cx - 196, 642));
        Add(Mirror(Box(cx - 248, 360, cx - 160, 560, 18)), MustardDark);
        Add(Mirror(Box(cx - 236, 404, cx - 196, 470, 8)), Tan, s => s.bevel = 6);

        // The long bus body.
        Add(Box(cx - 180, 120, cx + 180, 870, 64), Mustard);

        // Windscreen: glowing green with a darker lower band and a shine.
        Add(Box(cx - 140, 150, cx + 140, 262, 34), Green,
            s => { s.speckled = false; s.bevel = 0; s.outline = 11; s.pattern = (p, c) => p.y > 228 ? GreenDark : c; });
        Add(Box(cx - 112, 166, cx - 40, 184, 9), Hex("B8FFCB"), s => { s.outline = 0; s.speckled = false; s.bevel = 0; });

        // Cream window bands down each side, with five lit passenger windows each.
        Add(Mirror(Box(cx - 164, 292, cx - 92, 812, 24)), Cream, s => s.bevel = 8);
        for (int i = 0; i < 5; i++)
        {
            float wy = 314 + i * 98;
            Add(Mirror(Box(cx - 152, wy, cx - 104, wy + 66, 16)), Lamp,
                s => { s.outline = 9; s.speckled = false; s.bevel = 0; s.pattern = WindowShine(cx - 152, wy, 48); });
        }

        // Centre roof: inset panel, small green screen (as on the player ship), a hatch and a vent.
        Add(Box(cx - 66, 300, cx + 66, 800, 26), MustardDark, s => s.outline = 9);
        Add(Box(cx - 34, 324, cx + 34, 372, 10), Green, s => { s.outline = 9; s.speckled = false; s.bevel = 0; s.glow = 26; s.glowColor = Green; });
        Add(Box(cx - 46, 430, cx + 46, 560, 18), Mustard, s => s.outline = 9);
        Add(Box(cx - 14, 456, cx + 14, 536, 6), Hex("E7A55A"), s => { s.outline = 8; s.bevel = 6; });
        for (int i = 0; i < 4; i++)
        {
            float vy = 640 + i * 34;
            Add(Box(cx - 40, vy, cx + 40, vy + 12, 6), Tan, s => { s.outline = 7; s.bevel = 0; s.speckled = false; });
        }
        return shapes;
    }

    /// <summary>Diagonal stripes in a left-side box, mirrored onto the right side.</summary>
    private static Paint HazardStripes(float x0, float y0, float x1, float y1) => (p, c) =>
    {
        float x = Mathf.Min(p.x, Size - p.x);
        if (x < x0 || x > x1 || p.y < y0 || p.y > y1)
            return c;
        return Mathf.Repeat((x + p.y) / 22f, 1f) < 0.5f ? Hazard : Ink;
    };

    /// <summary>A shine in the top-left corner of a left-side window and of its right-side twin.</summary>
    private static Paint WindowShine(float x0, float y0, float width) => (p, c) =>
    {
        float left = p.x < Size / 2f ? x0 : Size - x0 - width;
        return p.x - left < 16f && p.y - y0 < 30f ? Color.Lerp(c, Color.white, 0.55f) : c;
    };

    // ---------------------------------------------------------------- helpers

    private static float RoundBox(Vector2 p, float x0, float y0, float x1, float y1, float r)
    {
        var c = new Vector2((x0 + x1) / 2f, (y0 + y1) / 2f);
        var h = new Vector2((x1 - x0) / 2f - r, (y1 - y0) / 2f - r);
        var q = new Vector2(Mathf.Abs(p.x - c.x) - h.x, Mathf.Abs(p.y - c.y) - h.y);
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    private static float Circle(Vector2 p, float x, float y, float r) => (p - new Vector2(x, y)).magnitude - r;

    private static Vector2 Gradient(Sdf sdf, Vector2 p)
    {
        const float e = 1f;
        var g = new Vector2(sdf(p + Vector2.right * e) - sdf(p - Vector2.right * e),
                            sdf(p + Vector2.up * e) - sdf(p - Vector2.up * e));
        return g.sqrMagnitude > 1e-6f ? g.normalized : Vector2.zero;
    }

    /// <summary>Small soft dark dots scattered over the hull (fixed seed, so repaints match).</summary>
    private static float[] SpeckleMask(int seed)
    {
        var mask = new float[Size * Size];
        var rng = new System.Random(seed);
        for (int i = 0; i < 1400; i++)
        {
            float x = (float)rng.NextDouble() * Size, y = (float)rng.NextDouble() * Size;
            float r = 1.5f + (float)rng.NextDouble() * 3.5f;
            float strength = 0.4f + (float)rng.NextDouble() * 0.6f;
            for (int py = Mathf.Max(0, (int)(y - r - 1)); py < Mathf.Min(Size, (int)(y + r + 2)); py++)
            for (int px = Mathf.Max(0, (int)(x - r - 1)); px < Mathf.Min(Size, (int)(x + r + 2)); px++)
            {
                float a = Mathf.Clamp01(r - new Vector2(px + 0.5f - x, py + 0.5f - y).magnitude) * strength;
                mask[py * Size + px] = Mathf.Max(mask[py * Size + px], a);
            }
        }
        return mask;
    }

    private static Color Over(Color dst, Color src)
    {
        float a = src.a + dst.a * (1f - src.a);
        if (a <= 0f)
            return Color.clear;
        Color rgb = (src * src.a + dst * dst.a * (1f - src.a)) / a;
        rgb.a = a;
        return rgb;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }
}
