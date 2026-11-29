using Godot;

namespace SanalMezat.Game;

/// <summary>
/// The stream screen's layout (DESIGN.md → Ekran): the walnut stall, the item with its tag, the name and story,
/// the countdown, the collection notebook and the legal line. Positions are in the 1080×1920 canvas.
/// Main fills the texts; this class only decides where and how they look.
/// </summary>
public partial class StreamScreen : Control
{
    public const string LegalText =
        "Bu tamamen ücretsiz bir sanal koleksiyon oyunudur. Oyun içi Altın ve eşyaların parasal değeri yoktur. " +
        "TikTok hediyeleri oyun sonucunu etkilemez. Yayın gerçek bir yayıncı tarafından yönetilir ve AI oyun spikeri kullanılır.";

    /// <summary>TikTok's AI disclosure; kept as its own sentence.</summary>
    public const string AiText = "AI destekli oyun spikeri, canlı yayıncı yönetiminde.";

    public Tape ModeTape { get; private set; } = null!;
    public ItemCard Card { get; private set; } = null!;
    public Label ItemName { get; private set; } = null!;
    public Label Story { get; private set; } = null!;
    public Label Timer { get; private set; } = null!;
    public Label BidLine { get; private set; } = null!;
    public Label Hint { get; private set; } = null!;
    public Label Leaderboard { get; private set; } = null!;
    public Label Log { get; private set; } = null!;
    public Label Caption { get; private set; } = null!;
    public Label Paused { get; private set; } = null!;
    public PanelContainer HostBox { get; private set; } = null!;
    public Label HostMessage { get; private set; } = null!;
    public Label Poll { get; private set; } = null!;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        var stall = new TextureRect
        {
            Texture = Look.Texture("res://art/ui/tezgah.png"),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        stall.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(stall);

        ModeTape = Place(new Tape(), 40, 34, 520, 110);
        ModeTape.RotationDegrees = -3;

        Card = Place(new ItemCard(), 0, 150, 1080, 900);

        ItemName = Place(Look.Label(Look.Display, 104, Look.Yazi), 60, 1060, 960, 250);
        ItemName.AddThemeConstantOverride("line_spacing", -18);

        // The story follows the name; a VBox keeps it under a one- or two-line name.
        _nameAndStory = Place(new VBoxContainer(), 60, 1060, 960, 380);
        _nameAndStory.AddThemeConstantOverride("separation", 14);
        ItemName.Reparent(_nameAndStory);
        Story = Look.Label(Look.Body, 42, Look.YaziSoluk);
        Story.AddThemeConstantOverride("line_spacing", 6);
        _nameAndStory.AddChild(Story);

        // Bottom-left column, top to bottom: countdown, "no bids yet", how to bid, the last two chat events.
        Timer = Place(Look.Label(Look.HandBold, 64, Look.Yazi), 60, 1440, 570, 84);
        BidLine = Place(Look.Label(Look.Hand, 38, Look.YaziSoluk), 60, 1522, 570, 50);
        Hint = Place(Look.Label(Look.Body, 32, Look.YaziSoluk), 60, 1572, 570, 88);
        // The chat log may hold many lines; only the newest two show, each cut to one line, and nothing ever
        // spills onto the legal text below (a fixed, clipping box with the label pinned to its bottom).
        var logArea = Place(new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Ignore }, 60, 1660, 570, 64);
        Log = Look.Label(Look.Body, 26, Look.YaziYasal);
        Log.AutowrapMode = TextServer.AutowrapMode.Off;
        Log.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        Log.VerticalAlignment = VerticalAlignment.Bottom;
        logArea.AddChild(Log);
        Log.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        Log.GrowVertical = GrowDirection.Begin;

        var notebook = Place(new Receipt(), 660, 1426, 360, 270);
        notebook.RotationDegrees = 2;
        Leaderboard = notebook.Lines;

        // Announcer subtitles share the "no bids yet" row (one line, cut short); that line hides while they show.
        Caption = Place(Look.Label(Look.Hand, 38, Look.Bant), 60, 1522, 570, 50);
        Caption.AutowrapMode = TextServer.AutowrapMode.Off;
        Caption.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        Caption.ClipText = true;
        Caption.Visible = false;

        HostBox = Place(new PanelContainer { Visible = false }, 80, 860, 920, 160);
        HostBox.AddThemeStyleboxOverride("panel", new Look.RoughPaper
        {
            Seed = 3,
            ContentMarginLeft = 28,
            ContentMarginRight = 28,
            ContentMarginTop = 18,
            ContentMarginBottom = 18,
        });
        HostBox.RotationDegrees = -1.5f;
        HostMessage = Look.Label(Look.HandBold, 44, Look.Murekkep);
        HostBox.AddChild(HostMessage);

        Poll = Place(Look.Label(Look.HandBold, 40, Look.Bant), 60, 1060, 960, 420);
        Poll.Visible = false;

        // Above the host's note: the host often writes one while the game is paused.
        Paused = Place(Look.Label(Look.HandBold, 56, Look.Murekkep), 120, 620, 840, 120);
        Paused.HorizontalAlignment = HorizontalAlignment.Center;
        Paused.Text = "oyun kısa bir süreliğine duraklatıldı";
        Paused.AddThemeStyleboxOverride("normal", new Look.RoughPaper
        {
            Paper = Look.Bant,
            Seed = 5,
            ContentMarginTop = 16,
            ContentMarginBottom = 16,
        });
        Paused.RotationDegrees = 2;
        Paused.Visible = false;

        var legal = Place(Look.Label(Look.Body, 28, Look.YaziYasal), 60, 1732, 960, 176);
        legal.Text = $"{LegalText}\n{AiText}";
    }

    private VBoxContainer _nameAndStory = null!;
    private string _sizedName = "";

    public override void _Process(double delta)
    {
        BidLine.Visible = !Caption.Visible;
        // The poll's options are written where the name and story sit; never both at once.
        _nameAndStory.Visible = !Poll.Visible;
        // A long name drops to a smaller size rather than taking two lines and pushing the story into the countdown.
        if (ItemName.Text != _sizedName)
        {
            _sizedName = ItemName.Text;
            var fits = Look.Display.GetStringSize(_sizedName, HorizontalAlignment.Left, -1, 104).X <= 960;
            ItemName.AddThemeFontSizeOverride("font_size", fits ? 104 : 80);
        }
    }

    private T Place<T>(T control, float x, float y, float width, float height) where T : Control
    {
        AddChild(control);
        control.Position = new Vector2(x, y);
        control.Size = new Vector2(width, height);
        if (control is Label label)
            label.CustomMinimumSize = new Vector2(width, 0);
        return control;
    }

    /// <summary>A strip of masking tape with a few handwritten words on it.</summary>
    public partial class Tape : Control
    {
        private readonly Texture2D? _texture = Look.Texture("res://art/ui/bant.png");
        private string _text = "";

        public string Text
        {
            get => _text;
            set { _text = value; QueueRedraw(); }
        }

        public override void _Draw()
        {
            if (_texture is not null)
                DrawTextureRect(_texture, new Rect2(Vector2.Zero, Size), false);
            var size = 54;
            var width = Look.HandBold.GetStringSize(_text, HorizontalAlignment.Left, -1, size).X;
            if (width > Size.X - 70)
                size = (int)(size * (Size.X - 70) / width);
            DrawString(Look.HandBold, new Vector2(0, Size.Y * 0.68f), _text, HorizontalAlignment.Center, Size.X, size, Look.Murekkep);
        }
    }

    /// <summary>The collection notebook: a torn receipt slip with the top collectors, pencilled.</summary>
    public partial class Receipt : Control
    {
        public Label Lines { get; }

        public Receipt()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            Lines = Look.Label(Look.Hand, 32, Look.Murekkep);
            Lines.AutowrapMode = TextServer.AutowrapMode.Off;
            Lines.ClipText = true;
            Lines.AddThemeConstantOverride("line_spacing", -6);
            AddChild(Lines);
        }

        public override void _Notification(int what)
        {
            // Size is set after the notebook enters the tree, so lay the lines out whenever it changes.
            if (what == NotificationResized)
            {
                Lines.Position = new Vector2(24, 66);
                Lines.Size = new Vector2(Size.X - 40, Size.Y - 90);
            }
        }

        public override void _Draw()
        {
            // Paper with a torn bottom edge and a hard drop shadow.
            var shape = Look.PaperEdge(new Rect2(Vector2.Zero, Size), seed: 11, wobble: 2.5f, tear: 8);
            var shadow = new Vector2[shape.Length];
            for (var i = 0; i < shape.Length; i++)
                shadow[i] = shape[i] + new Vector2(8, 10);
            DrawColoredPolygon(shadow, Look.Shadow(0.4f));
            DrawColoredPolygon(shape, Look.Keten);
            DrawString(Look.HandBold, new Vector2(24, 48), "koleksiyon defteri", HorizontalAlignment.Left, -1, 36, Look.Murekkep);
            DrawLine(new Vector2(24, 58), new Vector2(Size.X - 30, 56), new Color(Look.Murekkep, 0.6f), 2);
        }
    }
}
