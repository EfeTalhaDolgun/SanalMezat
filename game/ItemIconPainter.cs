using System;
using System.Collections.Generic;
using Godot;
using SanalMezat.Core.Items;

namespace SanalMezat.Game;

/// <summary>
/// Draws an item's icon from simple shapes (original artwork, no image files). Shapes are laid out
/// in a 100×100 box centred on (0,0), y pointing down; the caller sets the transform for size.
/// The icon key picks the shape, the palette picks colours and finish.
/// </summary>
public static class ItemIconPainter
{
    private const float Outline = 3f;

    private sealed class Brush
    {
        public required CanvasItem Canvas;
        public required Color Main;
        public required Color Accent;
        public required Color Edge;
        public required Color Light;
        public required Color Dark;
        public required float Alpha;

        public void Poly(Color fill, params Vector2[] points)
        {
            Canvas.DrawColoredPolygon(points, Fade(fill));
            var closed = new Vector2[points.Length + 1];
            points.CopyTo(closed, 0);
            closed[^1] = points[0];
            Canvas.DrawPolyline(closed, Edge, Outline, antialiased: true);
        }

        public void Poly(params Vector2[] points) => Poly(Main, points);

        public void Box(Color fill, float x, float y, float w, float h) =>
            Poly(fill, new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h));

        public void Ellipse(Color fill, float cx, float cy, float rx, float ry) =>
            Poly(fill, EllipsePoints(cx, cy, rx, ry));

        public void Circle(Color fill, float cx, float cy, float r) => Ellipse(fill, cx, cy, r, r);

        public void Line(Color color, float x1, float y1, float x2, float y2, float width = Outline) =>
            Canvas.DrawLine(new(x1, y1), new(x2, y2), Fade(color), width, antialiased: true);

        public void Curve(Color color, float width, params Vector2[] points) =>
            Canvas.DrawPolyline(points, Fade(color), width, antialiased: true);

        /// <summary>A thick stroke with an outline (handles, chains, bows).</summary>
        public void Stroke(Color color, float width, params Vector2[] points)
        {
            Canvas.DrawPolyline(points, Edge, width + 2 * Outline, antialiased: true);
            Canvas.DrawPolyline(points, Fade(color), width, antialiased: true);
        }

        public void Ring(Color color, float cx, float cy, float rx, float ry, float width)
        {
            var points = EllipsePoints(cx, cy, rx, ry);
            var closed = new Vector2[points.Length + 1];
            points.CopyTo(closed, 0);
            closed[^1] = points[0];
            Stroke(color, width, closed);
        }

        private Color Fade(Color c) => new(c.R, c.G, c.B, c.A * Alpha);
    }

    public static void Paint(CanvasItem canvas, string iconKey, ItemPalette palette)
    {
        var main = new Color(palette.Primary);
        var accent = new Color(palette.Secondary);
        var brush = new Brush
        {
            Canvas = canvas,
            Main = main,
            Accent = accent,
            // Dark items get a light outline so they stay visible on the dark card.
            Edge = main.Luminance < 0.22f ? new Color("d9d2ff") : main.Darkened(0.65f),
            Light = main.Lightened(0.45f),
            Dark = main.Darkened(0.35f),
            Alpha = palette.Finish == Finish.Glass ? 0.78f : 1f,
        };

        DrawAura(canvas, palette.Finish, main);
        if (!Shapes.TryGetValue(iconKey, out var shape))
            shape = Shapes["orb"];
        shape(brush);
        DrawFinish(canvas, palette.Finish, brush);
    }

    /// <summary>Every icon key the painter knows (used to check the item generator's keys).</summary>
    public static IEnumerable<string> KnownIcons => Shapes.Keys;

    private static void DrawAura(CanvasItem canvas, Finish finish, Color main)
    {
        var aura = finish switch
        {
            Finish.Glow => main,
            Finish.Shadow => new Color("1a1030"),
            _ => (Color?)null,
        };
        if (aura is not { } color)
            return;
        for (var r = 62f; r > 36f; r -= 4f)
            canvas.DrawCircle(Vector2.Zero, r, new Color(color, finish == Finish.Shadow ? 0.12f : 0.07f));
    }

    private static void DrawFinish(CanvasItem canvas, Finish finish, Brush brush)
    {
        switch (finish)
        {
            case Finish.Metal:
                Sparkle(canvas, new Vector2(-18, -26), 9, Colors.White);
                Sparkle(canvas, new Vector2(20, 18), 5, new Color(1, 1, 1, 0.8f));
                break;
            case Finish.Glass:
                Sparkle(canvas, new Vector2(-16, -22), 11, Colors.White);
                Sparkle(canvas, new Vector2(14, -30), 5, new Color(1, 1, 1, 0.85f));
                break;
            case Finish.Glow:
                Sparkle(canvas, new Vector2(-30, -34), 7, brush.Light);
                Sparkle(canvas, new Vector2(32, -20), 6, brush.Light);
                Sparkle(canvas, new Vector2(26, 34), 5, brush.Light);
                break;
            case Finish.Rust:
                foreach (var (x, y, r) in new[] { (-6f, -4f, 3.5f), (5f, 9f, 2.5f), (-2f, 16f, 2f) })
                    canvas.DrawCircle(new Vector2(x, y), r, new Color("6b3a1e", 0.85f));
                break;
        }
    }

    public static void Sparkle(CanvasItem canvas, Vector2 at, float size, Color color)
    {
        var thin = size * 0.22f;
        canvas.DrawColoredPolygon(
        [
            at + new Vector2(0, -size), at + new Vector2(thin, -thin), at + new Vector2(size, 0), at + new Vector2(thin, thin),
            at + new Vector2(0, size), at + new Vector2(-thin, thin), at + new Vector2(-size, 0), at + new Vector2(-thin, -thin),
        ], color);
    }

    private static Vector2[] EllipsePoints(float cx, float cy, float rx, float ry, int segments = 40)
    {
        var points = new Vector2[segments];
        for (var i = 0; i < segments; i++)
        {
            var a = Mathf.Tau * i / segments;
            points[i] = new Vector2(cx + rx * Mathf.Cos(a), cy + ry * Mathf.Sin(a));
        }
        return points;
    }

    private static Vector2[] ArcPoints(float cx, float cy, float r, float fromDeg, float toDeg, int segments = 24)
    {
        var points = new Vector2[segments + 1];
        for (var i = 0; i <= segments; i++)
        {
            var a = Mathf.DegToRad(Mathf.Lerp(fromDeg, toDeg, (float)i / segments));
            points[i] = new Vector2(cx + r * Mathf.Cos(a), cy + r * Mathf.Sin(a));
        }
        return points;
    }

    private static Vector2 V(float x, float y) => new(x, y);

    private static readonly Color Wood = new("8a5a35");
    private static readonly Color Parchment = new("efe2c0");
    private static readonly Color Ink = new("3a2c1e");
    private static readonly Color GlassTint = new("cfefff");

    private static readonly Dictionary<string, Action<Brush>> Shapes = new()
    {
        ["sword"] = b =>
        {
            b.Poly(b.Light, V(0, -48), V(8, -38), V(8, 16), V(-8, 16), V(-8, -38));
            b.Line(b.Dark, 0, -38, 0, 12, 2);
            b.Box(b.Accent, -24, 16, 48, 9);
            b.Box(b.Dark, -4, 25, 8, 16);
            b.Circle(b.Accent, 0, 45, 6);
        },
        ["dagger"] = b =>
        {
            b.Poly(b.Light, V(0, -34), V(7, -22), V(7, 8), V(-7, 8), V(-7, -22));
            b.Box(b.Accent, -18, 8, 36, 8);
            b.Box(b.Dark, -4, 16, 8, 16);
            b.Circle(b.Main, 0, 36, 6);
        },
        ["shield"] = b =>
        {
            b.Poly(V(-34, -38), V(34, -38), V(34, 2), V(0, 44), V(-34, 2));
            b.Poly(b.Accent, V(-17, -24), V(17, -24), V(17, 0), V(0, 22), V(-17, 0));
            b.Circle(b.Light, 0, -6, 7);
        },
        ["potion"] = b =>
        {
            b.Box(new Color(GlassTint, 0.8f), -9, -30, 18, 22);
            b.Box(Wood, -11, -40, 22, 10);
            b.Circle(new Color(GlassTint, 0.9f), 0, 14, 28);
            b.Poly(b.Main, ArcPoints(0, 14, 25, 10, 170));
            b.Circle(b.Light, -10, 18, 4);
        },
        ["ring"] = b =>
        {
            b.Ring(b.Accent, 0, 10, 28, 28, 9);
            b.Poly(b.Main, V(0, -36), V(13, -24), V(0, -12), V(-13, -24));
        },
        ["amulet"] = b =>
        {
            b.Stroke(b.Accent, 3, V(-22, -46), V(0, -14), V(22, -46));
            b.Poly(V(0, -16), V(24, 10), V(0, 42), V(-24, 10));
            b.Circle(b.Accent, 0, 10, 8);
        },
        ["compass"] = b =>
        {
            b.Circle(b.Accent, 0, 4, 38);
            b.Circle(Parchment, 0, 4, 30);
            b.Poly(b.Main, V(0, -22), V(7, 4), V(-7, 4));
            b.Poly(b.Dark, V(0, 30), V(7, 4), V(-7, 4));
            b.Circle(b.Accent, 0, 4, 4);
            b.Box(b.Accent, -6, -42, 12, 8);
        },
        ["lantern"] = b =>
        {
            b.Ring(b.Dark, 0, -40, 9, 7, 3);
            b.Poly(b.Dark, V(-16, -32), V(16, -32), V(24, -22), V(-24, -22));
            b.Box(new Color(b.Accent, 0.9f), -20, -22, 40, 46);
            b.Circle(b.Light, 0, 2, 9);
            b.Line(b.Dark, -7, -22, -7, 24);
            b.Line(b.Dark, 7, -22, 7, 24);
            b.Box(b.Dark, -26, 24, 52, 10);
        },
        ["scroll"] = b =>
        {
            b.Box(Parchment, -28, -28, 56, 56);
            foreach (var y in new[] { -14f, -4f, 6f, 16f })
                b.Line(Ink, -18, y, 18, y, 2);
            b.Box(b.Main, -36, -40, 72, 13);
            b.Box(b.Main, -36, 27, 72, 13);
        },
        ["crown"] = b =>
        {
            b.Poly(V(-38, 22), V(-38, -22), V(-19, 0), V(0, -34), V(19, 0), V(38, -22), V(38, 22));
            b.Box(b.Accent, -38, 22, 76, 14);
            b.Circle(b.Light, 0, -34, 5);
            b.Circle(b.Light, -38, -22, 4);
            b.Circle(b.Light, 38, -22, 4);
            b.Circle(new Color("e0245e"), 0, 29, 5);
        },
        ["helmet"] = b =>
        {
            b.Poly(b.Accent, V(-6, -44), V(6, -44), V(10, -28), V(-10, -28));
            var dome = ArcPoints(0, 8, 34, 180, 360);
            var shape = new List<Vector2>(dome) { V(34, 40), V(16, 40), V(16, 22), V(-16, 22), V(-16, 40), V(-34, 40) };
            b.Poly(shape.ToArray());
            b.Box(b.Dark, -26, 4, 52, 8);
        },
        ["boots"] = b =>
        {
            b.Poly(V(-22, -36), V(6, -36), V(6, 16), V(36, 22), V(36, 38), V(-22, 38));
            b.Box(b.Accent, -26, -44, 36, 12);
            b.Box(b.Dark, -22, 38, 58, 7);
        },
        ["bow"] = b =>
        {
            var limb = ArcPoints(-34, 0, 48, -62, 62);
            b.Stroke(b.Main, 7, limb);
            b.Line(b.Accent, limb[0].X, limb[0].Y, limb[^1].X, limb[^1].Y, 2);
            b.Box(b.Dark, 8, -9, 9, 18);
        },
        ["staff"] = b =>
        {
            b.Stroke(Wood, 8, V(0, 46), V(0, -22));
            b.Stroke(b.Accent, 3, V(-12, -22), V(-10, -42));
            b.Stroke(b.Accent, 3, V(12, -22), V(10, -42));
            b.Circle(b.Main, 0, -34, 13);
            b.Circle(b.Light, -4, -38, 4);
        },
        ["gem"] = b =>
        {
            b.Poly(V(-32, -10), V(-16, -32), V(16, -32), V(32, -10), V(0, 42));
            b.Line(b.Light, -32, -10, 32, -10, 2);
            b.Line(b.Light, -16, -32, -8, -10, 2);
            b.Line(b.Light, 16, -32, 8, -10, 2);
            b.Line(b.Light, -8, -10, 0, 42, 2);
            b.Line(b.Light, 8, -10, 0, 42, 2);
        },
        ["map"] = b =>
        {
            b.Poly(Parchment, V(-40, -28), V(-14, -34), V(14, -28), V(40, -34), V(40, 30), V(14, 36), V(-14, 30), V(-40, 36));
            b.Line(Ink, -14, -34, -14, 30, 1.5f);
            b.Line(Ink, 14, -28, 14, 36, 1.5f);
            for (var i = 0; i < 5; i++)
                b.Line(b.Main, -30 + i * 11, 18 - i * 6, -25 + i * 11, 15 - i * 6, 3);
            b.Line(new Color("c0392b"), 22, -22, 32, -12, 4);
            b.Line(new Color("c0392b"), 32, -22, 22, -12, 4);
        },
        ["key"] = b =>
        {
            b.Ring(b.Main, -24, 0, 13, 13, 7);
            b.Box(b.Main, -10, -4, 50, 8);
            b.Box(b.Main, 28, 4, 6, 12);
            b.Box(b.Main, 18, 4, 5, 8);
        },
        ["feather"] = b =>
        {
            b.Poly(V(2, -48), V(16, -22), V(13, 18), V(2, 38), V(-11, 18), V(-14, -22));
            b.Line(b.Accent, 2, -44, 0, 48, 3);
            for (var y = -28f; y <= 18f; y += 11f)
            {
                b.Line(b.Dark, 1, y, 11, y - 7, 1.5f);
                b.Line(b.Dark, 1, y, -9, y - 7, 1.5f);
            }
        },
        ["scale"] = b =>
        {
            var arc = ArcPoints(0, -2, 36, 0, 180);
            var shape = new List<Vector2> { V(0, -40) };
            shape.AddRange(arc);
            b.Poly(shape.ToArray());
            b.Curve(b.Light, 3, ArcPoints(0, -2, 24, 20, 160));
            b.Curve(b.Light, 3, ArcPoints(0, -2, 12, 30, 150));
        },
        ["mask"] = b =>
        {
            b.Ellipse(b.Main, 0, 0, 34, 42);
            b.Ellipse(b.Dark, -13, -8, 9, 6);
            b.Ellipse(b.Dark, 13, -8, 9, 6);
            b.Curve(b.Accent, 4, ArcPoints(0, 10, 14, 20, 160, 12));
            b.Line(b.Accent, -26, -24, -8, -20, 3);
            b.Line(b.Accent, 26, -24, 8, -20, 3);
        },
        ["book"] = b =>
        {
            b.Box(Parchment, -24, -36, 54, 72);
            b.Box(b.Main, -32, -40, 56, 80);
            b.Box(b.Dark, -32, -40, 10, 80);
            b.Circle(b.Accent, 1, 0, 11);
            b.Poly(b.Light, V(1, -7), V(7, 0), V(1, 7), V(-5, 0));
        },
        ["chalice"] = b =>
        {
            b.Poly(V(-30, -38), V(30, -38), V(20, -10), V(0, -2), V(-20, -10));
            b.Box(b.Main, -4, -4, 8, 30);
            b.Poly(V(-24, 38), V(24, 38), V(14, 26), V(-14, 26));
            b.Circle(b.Accent, 0, -22, 6);
        },
        ["hammer"] = b =>
        {
            b.Box(Wood, -4, -14, 8, 60);
            b.Box(b.Main, -32, -40, 64, 26);
            b.Box(b.Accent, -6, -40, 12, 26);
        },
        ["cloak"] = b =>
        {
            b.Poly(V(-16, -40), V(16, -40), V(40, 40), V(-40, 40));
            b.Line(b.Dark, -6, -30, -18, 38, 2);
            b.Line(b.Dark, 6, -30, 18, 38, 2);
            b.Circle(b.Accent, 0, -36, 7);
        },
        ["orb"] = b =>
        {
            b.Poly(b.Accent, V(-22, 40), V(22, 40), V(12, 26), V(-12, 26));
            b.Circle(b.Main, 0, -2, 30);
            b.Circle(b.Light, -10, -12, 7);
        },
        ["horn"] = b =>
        {
            // A curved horn: narrow mouthpiece on the left, wide bell opening on the right.
            var outer = new List<Vector2>();
            var inner = new List<Vector2>();
            Vector2 mouth = default, mouthNormal = default;
            for (var i = 0; i <= 20; i++)
            {
                var t = i / 20f;
                var a = Mathf.DegToRad(Mathf.Lerp(205, 330, t));
                var r = Mathf.Lerp(4, 24, t * t);
                var centre = new Vector2(46 * Mathf.Cos(a) - 2, 34 + 46 * Mathf.Sin(a));
                var normal = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                outer.Add(centre + normal * r);
                inner.Insert(0, centre - normal * r);
                (mouth, mouthNormal) = (centre, normal);
            }
            outer.AddRange(inner);
            b.Poly(outer.ToArray());
            b.Stroke(b.Accent, 4, ArcPoints(-2, 34, 46, 240, 250, 4));
            b.Stroke(b.Accent, 4, ArcPoints(-2, 34, 46, 285, 295, 4));
            var rim = new Vector2[24];
            var along = new Vector2(-mouthNormal.Y, mouthNormal.X);
            for (var i = 0; i < rim.Length; i++)
            {
                var a = Mathf.Tau * i / rim.Length;
                rim[i] = mouth + mouthNormal * (24 * Mathf.Cos(a)) + along * (7 * Mathf.Sin(a));
            }
            b.Poly(b.Dark, rim);
        },
        ["bell"] = b =>
        {
            b.Ring(b.Dark, 0, -40, 7, 6, 3);
            b.Poly(V(-11, -34), V(11, -34), V(17, -18), V(20, 8), V(36, 24), V(-36, 24), V(-20, 8), V(-17, -18));
            b.Box(b.Accent, -36, 22, 72, 6);
            b.Circle(b.Dark, 0, 34, 7);
        },
        ["mirror"] = b =>
        {
            b.Box(b.Accent, -5, 26, 10, 22);
            b.Ellipse(b.Accent, 0, -8, 30, 38);
            b.Ellipse(GlassTint, 0, -8, 22, 30);
            b.Line(Colors.White, -10, -24, 2, -32, 3);
        },
        ["gloves"] = b =>
        {
            b.Box(b.Main, -24, -38, 9, 32);
            b.Box(b.Main, -13, -44, 9, 38);
            b.Box(b.Main, -2, -42, 9, 36);
            b.Box(b.Main, 9, -36, 9, 30);
            b.Poly(V(18, -4), V(32, -18), V(38, -12), V(22, 12));
            b.Box(b.Main, -26, -10, 46, 32);
            b.Box(b.Accent, -26, 22, 46, 16);
        },
        ["belt"] = b =>
        {
            b.Box(b.Main, -48, -10, 96, 20);
            b.Ring(b.Accent, 0, 0, 15, 17, 5);
            b.Line(b.Accent, -4, 0, 14, 0, 4);
            foreach (var x in new[] { 26f, 34f, 42f })
                b.Canvas.DrawCircle(V(x, 0), 2, b.Dark);
        },
        ["spear"] = b =>
        {
            b.Stroke(Wood, 6, V(0, 48), V(0, -18));
            b.Poly(b.Light, V(0, -50), V(11, -24), V(0, -14), V(-11, -24));
            b.Stroke(b.Main, 4, V(-2, -12), V(-14, -2), V(-8, 8));
        },
        ["axe"] = b =>
        {
            b.Stroke(Wood, 8, V(-6, 46), V(-6, -42));
            b.Poly(b.Light, V(-2, -36), V(30, -46), V(40, -12), V(32, 20), V(-2, 8));
            b.Poly(b.Main, V(-10, -30), V(-28, -22), V(-10, -10));
        },
        ["necklace"] = b =>
        {
            b.Stroke(b.Accent, 3, ArcPoints(0, -40, 32, 0, 180, 24));
            foreach (var p in ArcPoints(0, -40, 32, 25, 155, 6))
                b.Canvas.DrawCircle(p, 4, b.Light);
            b.Circle(b.Main, 0, 6, 13);
            b.Circle(b.Light, -4, 2, 4);
        },
        ["bracelet"] = b =>
        {
            b.Ring(b.Main, 0, 4, 36, 22, 12);
            foreach (var x in new[] { -18f, 0f, 18f })
                b.Circle(b.Accent, x, 26 - Mathf.Abs(x) * 0.25f, 5);
        },
        ["hourglass"] = b =>
        {
            b.Poly(new Color(GlassTint, 0.75f), V(-22, -34), V(22, -34), V(3, 0), V(22, 34), V(-22, 34), V(-3, 0));
            b.Poly(b.Main, V(-8, -12), V(8, -12), V(0, -2));
            b.Poly(b.Main, V(0, 14), V(18, 32), V(-18, 32));
            b.Box(b.Accent, -28, -42, 56, 8);
            b.Box(b.Accent, -28, 34, 56, 8);
        },
        ["telescope"] = b =>
        {
            b.Stroke(Wood, 4, V(0, 8), V(-16, 46));
            b.Stroke(Wood, 4, V(0, 8), V(16, 46));
            b.Poly(b.Main, V(-40, 14), V(-34, 2), V(-6, -10), V(-2, 4));
            b.Poly(b.Accent, V(-8, -12), V(-2, 6), V(24, -6), V(18, -24));
            b.Poly(b.Main, V(16, -26), V(22, -4), V(42, -14), V(36, -36));
        },
        ["cup"] = b =>
        {
            b.Ellipse(b.Accent, 0, 32, 40, 9);
            b.Ring(b.Main, 26, 0, 10, 12, 6);
            b.Poly(V(-26, -22), V(26, -22), V(22, 26), V(-22, 26));
            b.Curve(new Color(1, 1, 1, 0.6f), 3, V(-8, -30), V(-4, -38), V(-8, -46));
            b.Curve(new Color(1, 1, 1, 0.6f), 3, V(6, -30), V(10, -38), V(6, -46));
        },
        ["instrument"] = b =>
        {
            b.Box(b.Accent, -4, -48, 8, 50);
            foreach (var y in new[] { -44f, -36f })
            {
                b.Box(b.Dark, -10, y, 6, 4);
                b.Box(b.Dark, 4, y, 6, 4);
            }
            b.Ellipse(b.Main, 0, 22, 24, 22);
            b.Circle(b.Dark, 0, 18, 6);
            b.Line(Parchment, -2, -44, -2, 40, 1);
            b.Line(Parchment, 2, -44, 2, 40, 1);
        },
        ["seed"] = b =>
        {
            var shape = new List<Vector2> { V(0, -36) };
            shape.AddRange(ArcPoints(0, 14, 26, -30, 210));
            b.Poly(shape.ToArray());
            b.Poly(new Color("5cc46b"), V(0, -36), V(16, -48), V(22, -42), V(6, -32));
            b.Curve(b.Light, 3, ArcPoints(0, 14, 16, 200, 250, 6));
        },
    };
}
