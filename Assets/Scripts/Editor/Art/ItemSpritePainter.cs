using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static SpritePainter;

/// <summary>
/// Paints the Food and Drink, Tech and Spoiled Food items added for community goals (step 15c):
/// a world sprite with a soft shadow (Assets/Art/Items, 175 pixels per unit) and a cargo icon
/// (Assets/Art/Items/Icons, 100 pixels per unit) for each, in the same cartoon style as the ships.
/// </summary>
public static class ItemSpritePainter
{
    private const int Size = 1024;
    private const float WorldPixelsPerUnit = 175f;
    private const float IconPixelsPerUnit = 100f;

    /// <summary>Item key (item_KEY.png, icon_KEY.png) and its design.</summary>
    private static readonly (string key, Func<List<Shape>> design)[] Items =
    {
        ("space_spuds", SpaceSpuds),
        ("comet_cocoa", CometCocoa),
        ("star_fruit", StarFruit),
        ("circuit_board", CircuitBoard),
        ("power_cell", PowerCell),
        ("spoiled_food", SpoiledFood),
    };

    public static string WorldPath(string key) => $"Assets/Art/Items/item_{key}.png";
    public static string IconPath(string key) => $"Assets/Art/Items/Icons/icon_{key}.png";
    public static IEnumerable<string> Keys { get { foreach (var i in Items) yield return i.key; } }

    [MenuItem("Tools/Art/Paint Item Sprites")]
    public static void PaintMenu()
    {
        Run();
        Debug.Log($"[Art] Painted {Items.Length} items.");
    }

    public static void Run()
    {
        int seed = 11;
        foreach ((string key, Func<List<Shape>> design) in Items)
        {
            List<Shape> shapes = design();
            Save(WorldPath(key), Render(shapes, Size, seed, 900, halo: 26f), Size, WorldPixelsPerUnit);
            Save(IconPath(key), Render(shapes, Size, seed, 900), Size, IconPixelsPerUnit);
            seed++;
        }
    }

    private static Sdf Box(float x0, float y0, float x1, float y1, float r) => p => RoundBox(p, x0, y0, x1, y1, r);
    private static Sdf Oval(float x, float y, float rx, float ry) => p => Ellipse(p, x, y, rx, ry);
    private static Sdf Dot(float x, float y, float r) => p => Circle(p, x, y, r);
    private static Sdf Line(float x0, float y0, float x1, float y1, float r) => p => Capsule(p, new Vector2(x0, y0), new Vector2(x1, y1), r);
    private static void Flat(Shape s) { s.bevel = 0; s.speckled = false; }

    // ---------------------------------------------------------------- Food and Drink

    /// <summary>A burlap sack of space potatoes with a little planet on its label.</summary>
    private static List<Shape> SpaceSpuds() => Sack(Hex("C9A26B"), Hex("B57D46"), Hex("F1E3C2"), Hex("57B86B"), false);

    /// <summary>What food becomes when it goes off: a droopy sack with a whiff coming off it.</summary>
    private static List<Shape> SpoiledFood() => Sack(Hex("9C9A6A"), Hex("6F5E3F"), Hex("C9C6A2"), Hex("8B8E5A"), true);

    private static List<Shape> Sack(Color cloth, Color potato, Color label, Color planet, bool spoiled)
    {
        var c = new ShapeList();
        if (spoiled)
            foreach (float x in new[] { 400f, 512f, 624f })
                c.Add(p => Wave(p, x, 70, 230, 16, 110, 9), Hex("A7C060"), s => { Flat(s); s.outline = 7; });
        c.Add(Oval(400, 340, 112, 82), potato);
        c.Add(Oval(626, 332, 116, 84), potato);
        c.Add(Oval(512, 290, 106, 86), potato);
        float sag = spoiled ? 30 : 0;
        c.Add(Box(248, 352 + sag, 776, 872, 150), cloth, s => s.bevel = 18);
        c.Add(Box(300, 384 + sag, 724, 420 + sag, 18), Color.Lerp(cloth, Ink, 0.35f), s => { s.outline = 8; s.speckled = false; });
        c.Add(Box(372, 560, 652, 730, 28), label, s => s.bevel = 8);
        c.Add(Dot(512, 645, 50), planet, s => s.outline = 9);
        c.Add(p => Mathf.Abs(Ellipse(p, 512, 652, 90, 22)) - 4, Color.Lerp(planet, Color.white, 0.4f), s => { Flat(s); s.outline = 5; });
        c.Add(p => Mathf.Max(Circle(p, 512, 645, 50), p.y - 646), planet, s => { s.outline = 9; s.speckled = false; s.bevel = 6; });
        if (spoiled)
        {
            c.Add(Dot(470, 786, 11), Ink, s => { Flat(s); s.outline = 0; });
            c.Add(Dot(554, 786, 11), Ink, s => { Flat(s); s.outline = 0; });
            c.Add(p => Wave(new Vector2(p.y, p.x), 826, 478, 546, 6, 34, 5), Ink, s => { Flat(s); s.outline = 0; });
        }
        return c.shapes;
    }

    /// <summary>A mug of cocoa with marshmallows, steam and a comet on the side.</summary>
    private static List<Shape> CometCocoa()
    {
        var c = new ShapeList();
        foreach (float x in new[] { 420f, 512f, 604f })
            c.Add(p => Wave(p, x, 90, 290, 18, 120, 10), Hex("F4EEE4"), s => { Flat(s); s.outline = 7; });
        c.Add(Cut(Dot(712, 590, 120), Dot(712, 590, 64)), Hex("3B9E9A"), s => s.bevel = 12);
        c.Add(Box(292, 340, 732, 860, 70), Hex("46B3AE"), s => s.bevel = 18);
        c.Add(Box(292, 470, 732, 560, 0), Hex("F1E3C2"), s => { s.outline = 0; s.bevel = 0; });
        c.Add(Oval(512, 362, 196, 44), Hex("6B3E26"), s => { s.outline = 10; s.bevel = 0; });
        c.Add(Box(420, 330, 470, 372, 12), Hex("FFF6EC"), s => s.outline = 7);
        c.Add(Box(520, 322, 572, 366, 12), Hex("FFF6EC"), s => s.outline = 7);
        c.Add(p => Polygon(p, new[] { new Vector2(380, 690), new Vector2(560, 640), new Vector2(560, 740) }), Hex("FFD15A"),
            s => { s.outline = 8; s.bevel = 0; s.speckled = false; });
        c.Add(Dot(592, 690, 50), Hex("FFB347"), s => { s.outline = 9; s.speckled = false; s.glow = 30; s.glowColor = Hex("FFD15A"); });
        return c.shapes;
    }

    /// <summary>A five-pointed star fruit with a leaf and stem.</summary>
    private static List<Shape> StarFruit()
    {
        var c = new ShapeList();
        Vector2[] star = StarPoints(512, 560, 340, 175, 5);
        Vector2[] inner = StarPoints(512, 560, 230, 118, 5);
        c.Add(Line(512, 230, 540, 160, 16), Hex("7A5432"), s => s.bevel = 6);
        c.Add(Oval(612, 190, 82, 38), Hex("5CB85C"), s => s.bevel = 10);
        c.Add(p => Polygon(p, star) - 24, Hex("D9DE48"), s => s.bevel = 22);
        c.Add(p => Polygon(p, inner) - 12, Hex("EFF07A"), s => { s.outline = 0; s.bevel = 0; });
        c.Add(Oval(430, 470, 46, 22), Hex("FFFFE0"), s => { s.outline = 0; Flat(s); });
        foreach (float a in new[] { 0f, 72f, 144f, 216f, 288f })
        {
            float r = a * Mathf.Deg2Rad - Mathf.PI / 2f;
            c.Add(Line(512, 560, 512 + Mathf.Cos(r) * 170, 560 + Mathf.Sin(r) * 170, 4), Hex("B9BE2E"), s => { Flat(s); s.outline = 0; });
        }
        return c.shapes;
    }

    // ---------------------------------------------------------------- Tech

    /// <summary>A green circuit board with gold traces and two chips.</summary>
    private static List<Shape> CircuitBoard()
    {
        var c = new ShapeList();
        Color gold = Hex("E8C14A");
        c.Add(Box(196, 286, 828, 738, 34), Hex("2F8F4E"), s => s.bevel = 16);
        foreach (var (x0, y0, x1, y1) in new[]
                 { (250f, 360f, 420f, 360f), (420f, 360f, 420f, 470f), (250f, 650f, 470f, 650f), (604f, 420f, 776f, 420f),
                   (604f, 600f, 776f, 600f), (690f, 600f, 690f, 690f), (300f, 520f, 400f, 520f) })
            c.Add(Line(x0, y0, x1, y1, 9), gold, s => { Flat(s); s.outline = 6; });
        foreach (var (x, y) in new[] { (250f, 360f), (250f, 650f), (776f, 420f), (776f, 600f), (690f, 690f), (300f, 520f) })
            c.Add(Dot(x, y, 18), gold, s => { s.outline = 7; s.speckled = false; s.bevel = 4; });
        c.Add(Box(420, 440, 604, 620, 16), Hex("3A3A44"), s => { s.bevel = 10; s.speckled = false; });
        for (int i = 0; i < 4; i++)
        {
            float y = 466 + i * 42;
            c.Add(Box(398, y, 420, y + 14, 3), Hex("C9CED6"), s => { s.outline = 5; Flat(s); });
            c.Add(Box(604, y, 626, y + 14, 3), Hex("C9CED6"), s => { s.outline = 5; Flat(s); });
        }
        c.Add(Dot(512, 530, 26), Hex("5EE6F0"), s => { s.outline = 7; Flat(s); s.glow = 34; s.glowColor = Hex("5EE6F0"); });
        c.Add(Box(640, 476, 744, 540, 10), Hex("3A3A44"), s => { s.speckled = false; s.bevel = 6; });
        return c.shapes;
    }

    /// <summary>A chunky power cell with a glowing window and a lightning bolt.</summary>
    private static List<Shape> PowerCell()
    {
        var c = new ShapeList();
        c.Add(Box(448, 176, 576, 262, 16), Hex("8A8F99"), s => s.bevel = 8);
        c.Add(Box(356, 236, 668, 856, 80), Hex("3B5BA9"), s => s.bevel = 20);
        c.Add(Box(356, 300, 668, 340, 0), Hex("2E4A8C"), s => { s.outline = 0; s.bevel = 0; });
        c.Add(Box(416, 380, 608, 790, 44), Hex("5EE6F0"),
            s => { s.outline = 10; s.speckled = false; s.bevel = 0; s.glow = 40; s.glowColor = Hex("5EE6F0"); });
        c.Add(Box(440, 404, 470, 520, 14), Hex("D6FBFF"), s => { s.outline = 0; Flat(s); });
        var bolt = new[]
        {
            new Vector2(540, 420), new Vector2(456, 610), new Vector2(516, 610), new Vector2(482, 760),
            new Vector2(578, 548), new Vector2(518, 548), new Vector2(560, 420),
        };
        c.Add(p => Polygon(p, bolt), Hex("FFF27A"), s => { s.outline = 8; Flat(s); });
        return c.shapes;
    }
}
