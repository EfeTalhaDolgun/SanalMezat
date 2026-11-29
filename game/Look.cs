using Godot;

namespace SanalMezat.Game;

/// <summary>
/// Colour and type tokens from DESIGN.md (Bitpazarı Tezgâhı). Every screen element takes its colours and fonts
/// from here, so a token changes in one place.
/// </summary>
public static partial class Look
{
    // ---- colours -------------------------------------------------------------------------------------
    public static readonly Color Ceviz = new("2B1D14");
    public static readonly Color CevizAcik = new("3A2719");
    public static readonly Color Kraft = new("C9A675");
    public static readonly Color KraftKenar = new("8A6A3D");
    public static readonly Color Murekkep = new("1A1A2E");
    public static readonly Color Bant = new("E8D27A");
    public static readonly Color Pas = new("9C4A1F");
    public static readonly Color Keten = new("E6DCC6");
    public static readonly Color Muhur = new("8F1D1D");
    public static readonly Color KadifeYesil = new("2F4A3A");
    public static readonly Color KadifeBordo = new("5A1A22");
    public static readonly Color Pirinc = new("C9A044");
    public static readonly Color PirincKoyu = new("6E5420");
    public static readonly Color Yazi = new("F1E6D0");
    public static readonly Color YaziSoluk = new("D9C9AA");
    public static readonly Color YaziYasal = new("BCA98A");

    /// <summary>Hard drop shadows: the darkest token, never pure black.</summary>
    public static Color Shadow(float alpha) => new(Murekkep, alpha);

    // ---- hand-cut paper ------------------------------------------------------------------------------

    /// <summary>
    /// A paper outline with a hand-cut edge: corners and edges wander a few pixels. The wobble comes from a fixed
    /// seed, so the same paper looks the same every frame. <paramref name="tear"/> makes the bottom edge torn.
    /// </summary>
    public static Vector2[] PaperEdge(Rect2 rect, int seed, float wobble = 3f, float tear = 0f)
    {
        var random = new RandomNumberGenerator { Seed = (ulong)seed };
        float Jitter() => random.RandfRange(-wobble, wobble);
        var points = new System.Collections.Generic.List<Vector2>();

        void Edge(Vector2 from, Vector2 to, Vector2 outward, float teeth)
        {
            var steps = Mathf.Max(2, (int)(from.DistanceTo(to) / 28));
            for (var i = 0; i < steps; i++)
            {
                var t = i / (float)steps;
                var push = teeth > 0 ? (i % 2 == 0 ? 1 : -1) * teeth * random.RandfRange(0.4f, 1f) : Jitter();
                points.Add(from.Lerp(to, t) + outward * push);
            }
        }

        var (a, b, c, d) = (rect.Position, new Vector2(rect.End.X, rect.Position.Y), rect.End, new Vector2(rect.Position.X, rect.End.Y));
        Edge(a + new Vector2(Jitter(), Jitter()), b, Vector2.Up, 0);
        Edge(b + new Vector2(Jitter(), Jitter()), c, Vector2.Right, 0);
        Edge(c + new Vector2(Jitter(), Jitter()), d, Vector2.Down, tear);
        Edge(d + new Vector2(Jitter(), Jitter()), a, Vector2.Left, 0);
        return points.ToArray();
    }

    /// <summary>A panel background of hand-cut paper with a hard shadow, for labels and panel containers.</summary>
    public partial class RoughPaper : StyleBox
    {
        public Color Paper { get; set; } = Keten;
        public int Seed { get; set; } = 1;

        public override void _Draw(Rid toCanvasItem, Rect2 rect)
        {
            var shape = PaperEdge(rect, Seed);
            var shadow = new Vector2[shape.Length];
            for (var i = 0; i < shape.Length; i++)
                shadow[i] = shape[i] + new Vector2(6, 8);
            RenderingServer.CanvasItemAddPolygon(toCanvasItem, shadow, new[] { Shadow(0.45f) });
            RenderingServer.CanvasItemAddPolygon(toCanvasItem, shape, new[] { Paper });
        }
    }

    // ---- type ----------------------------------------------------------------------------------------
    private static Font? _display, _body, _numbers, _hand, _handBold;

    /// <summary>Item name: Bricolage Grotesque ExtraBold at a display optical size.</summary>
    public static Font Display => _display ??= Bricolage(weight: 800, opticalSize: 96);

    /// <summary>Story, legal text, hints: Bricolage Grotesque Medium.</summary>
    public static Font Body => _body ??= Bricolage(weight: 500, opticalSize: 24);

    /// <summary>Bids and countdowns: Bricolage Grotesque ExtraBold.</summary>
    public static Font Numbers => _numbers ??= Bricolage(weight: 800, opticalSize: 72);

    /// <summary>Short handwritten bits only (tag, tape, notebook): Kalam.</summary>
    public static Font Hand => _hand ??= Load("res://fonts/Kalam-Regular.ttf");

    public static Font HandBold => _handBold ??= Load("res://fonts/Kalam-Bold.ttf");

    private static Font Bricolage(int weight, int opticalSize)
    {
        var textServer = TextServerManager.GetPrimaryInterface();
        return new FontVariation
        {
            BaseFont = Load("res://fonts/BricolageGrotesque.ttf"),
            VariationOpentype = new Godot.Collections.Dictionary
            {
                { textServer.NameToTag("wght"), weight },
                { textServer.NameToTag("opsz"), opticalSize },
            },
        };
    }

    private static Font Load(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Font>(path) : ThemeDB.FallbackFont;

    // ---- textures ------------------------------------------------------------------------------------
    /// <summary>A rendered texture from game/art, or null when it is missing (callers draw a fallback).</summary>
    public static Texture2D? Texture(string path) =>
        ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;

    public static Texture2D? ItemArt(string key) => Texture($"res://art/items/{key}.png");

    /// <summary>A label in one of the screen's fonts, wrapping by word.</summary>
    public static Label Label(Font font, int size, Color colour)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontOverride("font", font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", colour);
        return label;
    }
}
