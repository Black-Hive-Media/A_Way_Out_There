using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Paints sprites in the game's cartoon style from signed distance fields: shapes drawn back to front,
/// each with a thick dark-brown outline, a bevel lit from the top left, optional speckles and glow.
/// Coordinates are pixels with y pointing down. Used by ShuttleSpritePainter and ItemSpritePainter.
/// </summary>
public static class SpritePainter
{
    public delegate float Sdf(Vector2 p);
    public delegate Color Paint(Vector2 p, Color baseColor);

    public static readonly Color Ink = Hex("2B2216");
    private static readonly Vector2 Light = new Vector2(-0.6f, -0.8f).normalized;

    public sealed class Shape
    {
        public Sdf sdf;
        public Color fill;
        public float outline = 13f;
        public float bevel = 10f;
        public bool speckled = true;
        public Paint pattern;
        public float glow;
        public Color glowColor;
    }

    /// <summary>A list of shapes with an Add that takes a tweak, so designs read top to bottom.</summary>
    public sealed class ShapeList
    {
        public readonly List<Shape> shapes = new List<Shape>();

        public Shape Add(Sdf sdf, Color fill, System.Action<Shape> tweak = null)
        {
            var s = new Shape { sdf = sdf, fill = fill };
            tweak?.Invoke(s);
            shapes.Add(s);
            return s;
        }
    }

    /// <param name="halo">Radius of a soft dark shadow behind the whole picture (world sprites); 0 = none.</param>
    public static Color[] Render(IList<Shape> shapes, int size, int speckleSeed, int speckleDots, float halo = 0f)
    {
        var pixels = new Color[size * size];
        float[] speckle = SpeckleMask(size, speckleSeed, speckleDots);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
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
                    float shade = Vector2.Dot(n, Light) * 0.22f * t;
                    f = shade > 0 ? Color.Lerp(f, Color.white, shade) : Color.Lerp(f, Ink, -shade);
                }
                if (s.speckled && speckle[y * size + x] > 0f)
                    f = Color.Lerp(f, Ink, 0.22f * speckle[y * size + x]);
                f.a = fa;
                c = Over(c, f);
            }
            pixels[(size - 1 - y) * size + x] = c;
        }
        if (halo > 0f)
            AddHalo(pixels, size, Mathf.RoundToInt(halo));
        return pixels;
    }

    /// <summary>Writes the PNG and imports it as a single sprite at this many pixels per unit.</summary>
    public static void Save(string path, Color[] pixels, int size, float pixelsPerUnit)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = pixelsPerUnit;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();
    }

    // ---------------------------------------------------------------- shapes

    public static float RoundBox(Vector2 p, float x0, float y0, float x1, float y1, float r)
    {
        var c = new Vector2((x0 + x1) / 2f, (y0 + y1) / 2f);
        var h = new Vector2((x1 - x0) / 2f - r, (y1 - y0) / 2f - r);
        var q = new Vector2(Mathf.Abs(p.x - c.x) - h.x, Mathf.Abs(p.y - c.y) - h.y);
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    public static float Circle(Vector2 p, float x, float y, float r) => (p - new Vector2(x, y)).magnitude - r;

    /// <summary>An ellipse (close enough to a true distance for outlines this thick).</summary>
    public static float Ellipse(Vector2 p, float x, float y, float rx, float ry)
    {
        var q = new Vector2((p.x - x) / rx, (p.y - y) / ry);
        float k = q.magnitude;
        return (k - 1f) * Mathf.Min(rx, ry);
    }

    /// <summary>A thick line from a to b with round ends.</summary>
    public static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - r;
    }

    /// <summary>A closed polygon (points in order).</summary>
    public static float Polygon(Vector2 p, IList<Vector2> v)
    {
        float d = Vector2.Dot(p - v[0], p - v[0]);
        float s = 1f;
        for (int i = 0, j = v.Count - 1; i < v.Count; j = i, i++)
        {
            Vector2 e = v[j] - v[i], w = p - v[i];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
            d = Mathf.Min(d, Vector2.Dot(b, b));
            bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
            if ((c1 && c2 && c3) || (!c1 && !c2 && !c3))
                s = -s;
        }
        return s * Mathf.Sqrt(d);
    }

    /// <summary>The corners of a star with this many points, its first point straight up.</summary>
    public static Vector2[] StarPoints(float x, float y, float outer, float inner, int points)
    {
        var v = new Vector2[points * 2];
        for (int i = 0; i < v.Length; i++)
        {
            float angle = -Mathf.PI / 2f + i * Mathf.PI / points;
            float r = i % 2 == 0 ? outer : inner;
            v[i] = new Vector2(x + Mathf.Cos(angle) * r, y + Mathf.Sin(angle) * r);
        }
        return v;
    }

    /// <summary>A wavy stroke going up from (x, y0) to (x, y1), for steam and smells.</summary>
    public static float Wave(Vector2 p, float x, float y0, float y1, float amplitude, float wavelength, float r)
    {
        if (p.y < y0 || p.y > y1)
        {
            Vector2 end = p.y < y0 ? new Vector2(x + amplitude * Mathf.Sin(y0 / wavelength * Mathf.PI * 2f), y0)
                                   : new Vector2(x + amplitude * Mathf.Sin(y1 / wavelength * Mathf.PI * 2f), y1);
            return (p - end).magnitude - r;
        }
        float cx = x + amplitude * Mathf.Sin(p.y / wavelength * Mathf.PI * 2f);
        return Mathf.Abs(p.x - cx) * 0.8f - r;
    }

    public static Sdf Union(params Sdf[] parts) => p =>
    {
        float d = float.MaxValue;
        foreach (Sdf s in parts)
            d = Mathf.Min(d, s(p));
        return d;
    };

    /// <summary>`shape` with `hole` cut out of it.</summary>
    public static Sdf Cut(Sdf shape, Sdf hole) => p => Mathf.Max(shape(p), -hole(p));

    // ---------------------------------------------------------------- helpers

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }

    private static Vector2 Gradient(Sdf sdf, Vector2 p)
    {
        const float e = 1f;
        var g = new Vector2(sdf(p + Vector2.right * e) - sdf(p - Vector2.right * e),
                            sdf(p + Vector2.up * e) - sdf(p - Vector2.up * e));
        return g.sqrMagnitude > 1e-6f ? g.normalized : Vector2.zero;
    }

    /// <summary>Small soft dark dots scattered over the picture (fixed seed, so repaints match).</summary>
    private static float[] SpeckleMask(int size, int seed, int dots)
    {
        var mask = new float[size * size];
        var rng = new System.Random(seed);
        float scale = size / 1024f;
        for (int i = 0; i < dots; i++)
        {
            float x = (float)rng.NextDouble() * size, y = (float)rng.NextDouble() * size;
            float r = (1.5f + (float)rng.NextDouble() * 3.5f) * scale;
            float strength = 0.4f + (float)rng.NextDouble() * 0.6f;
            for (int py = Mathf.Max(0, (int)(y - r - 1)); py < Mathf.Min(size, (int)(y + r + 2)); py++)
            for (int px = Mathf.Max(0, (int)(x - r - 1)); px < Mathf.Min(size, (int)(x + r + 2)); px++)
            {
                float a = Mathf.Clamp01(r - new Vector2(px + 0.5f - x, py + 0.5f - y).magnitude) * strength;
                mask[py * size + px] = Mathf.Max(mask[py * size + px], a);
            }
        }
        return mask;
    }

    /// <summary>A soft dark shadow around the picture: its alpha blurred, drawn underneath.</summary>
    private static void AddHalo(Color[] pixels, int size, int radius)
    {
        var alpha = new float[size * size];
        for (int i = 0; i < alpha.Length; i++)
            alpha[i] = pixels[i].a;
        for (int pass = 0; pass < 2; pass++)
        {
            alpha = BoxBlur(alpha, size, radius, true);
            alpha = BoxBlur(alpha, size, radius, false);
        }
        var shadow = new Color(0.08f, 0.05f, 0.03f, 0f);
        for (int i = 0; i < pixels.Length; i++)
        {
            shadow.a = Mathf.Clamp01(alpha[i] * 1.6f) * 0.7f;
            pixels[i] = Over(shadow, pixels[i]);
        }
    }

    private static float[] BoxBlur(float[] src, int size, int r, bool horizontal)
    {
        var dst = new float[src.Length];
        float inv = 1f / (2 * r + 1);
        for (int line = 0; line < size; line++)
        {
            float sum = 0f;
            for (int k = -r; k <= r; k++)
                sum += Sample(src, size, line, k, horizontal);
            for (int i = 0; i < size; i++)
            {
                dst[horizontal ? line * size + i : i * size + line] = sum * inv;
                sum += Sample(src, size, line, i + r + 1, horizontal) - Sample(src, size, line, i - r, horizontal);
            }
        }
        return dst;
    }

    private static float Sample(float[] src, int size, int line, int i, bool horizontal)
    {
        if (i < 0 || i >= size)
            return 0f;
        return src[horizontal ? line * size + i : i * size + line];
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
}
