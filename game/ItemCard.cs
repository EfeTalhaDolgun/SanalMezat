using System;
using System.Collections.Generic;
using Godot;
using SanalMezat.Core.Items;

namespace SanalMezat.Game;

/// <summary>
/// The item on the stall (DESIGN.md → Ürün kartı, Nadirlik, Satıldı). Rarity changes where the item is laid out:
/// bare walnut with a tape label (Sıradan), a stitched linen card with a wax seal (Nadir), a velvet tray with brass
/// corners (Destansı), a glass display case with a brass plate (Efsanevi). Each has its own entrance and sound.
/// A kraft price tag hangs from the item; bids are written on it, the old price struck through.
/// When sold, a red wax seal is pressed over the item and the tag's string is cut.
/// Drawn in a 1080×900 design box and scaled to whatever size the layout gives it.
/// </summary>
public partial class ItemCard : Control
{
    private const float DesignWidth = 1080f;
    private const float DesignHeight = 900f;
    private const int MaxOldPrices = 2;

    // Tag: its hole hangs at TagHole; the tag texture's own hole is at (92, 64) of a 360×460 image.
    private static readonly Vector2 TagHole = new(858, 210);
    private static readonly Vector2 TagHoleInTexture = new(92, 64);
    private const float TagScale = 0.86f;
    private const float TagAngle = 0.07f; // ~4°; paper never leans past 6° (DESIGN.md)
    private const float FallenTagAngle = 0.1f;
    private const float SwingAngle = 0.052f; // ±3°

    private static readonly Texture2D? TagTexture = Look.Texture("res://art/ui/etiket-kraft.png");
    private static readonly Texture2D? TapeTexture = Look.Texture("res://art/ui/bant.png");
    private static readonly Texture2D? LinenTexture = Look.Texture("res://art/ui/keten-kart.png");
    private static readonly Texture2D? SealTexture = Look.Texture("res://art/ui/muhur.png");
    private static readonly Texture2D? TrayTexture = Look.Texture("res://art/ui/kadife-tepsi.png");
    private static readonly Texture2D? CaseTexture = Look.Texture("res://art/ui/vitrin.png");
    private static readonly Texture2D? GlassTexture = Look.Texture("res://art/ui/vitrin-cam.png");
    private static readonly Texture2D? SoldTexture = Look.Texture("res://art/ui/satildi.png");

    private AuctionItem? _item;
    private Texture2D? _art;
    private Rect2? _paintedBounds;
    private Vector2? _stringAnchor;
    private Rect2 _itemBox;

    private long _price;
    private string? _bidder;
    private readonly List<long> _oldPrices = new();
    private (string Winner, long Amount)? _sold;

    private double _introAge = double.MaxValue;
    private double _swingAge = double.MaxValue;
    private double _strikeAge = double.MaxValue;
    private double _soldAge = double.MaxValue;

    private AudioStreamPlayer _sound = null!;
    private bool _sealSoundPlayed;

    public override void _Ready()
    {
        if (CustomMinimumSize == Vector2.Zero)
            CustomMinimumSize = new Vector2(0, DesignHeight);
        MouseFilter = MouseFilterEnum.Ignore;
        _sound = new AudioStreamPlayer { VolumeDb = -12 };
        AddChild(_sound);
    }

    /// <summary>Puts an item on the stall. The entrance plays only when the item changes.</summary>
    public void ShowItem(AuctionItem item) => ShowItem(item, item.StartingPrice);

    public void ShowItem(AuctionItem item, long startingPrice)
    {
        if (_item?.Id == item.Id)
            return;
        _item = item;
        _art = Look.ItemArt(item.IconKey);
        _itemBox = ItemBoxFor(item.Rarity);
        _paintedBounds = PaintedBounds(_art, _itemBox);
        _stringAnchor = StringAnchor(_art, _itemBox);
        _price = startingPrice;
        _bidder = null;
        _oldPrices.Clear();
        _sold = null;
        _introAge = 0;
        _swingAge = _strikeAge = _soldAge = double.MaxValue;
        _sealSoundPlayed = false;
        Play(item.Rarity switch
        {
            Rarity.Rare => "nadir",
            Rarity.Epic => "destansi",
            Rarity.Legendary => "efsanevi",
            _ => "siradan",
        });
        QueueRedraw();
    }

    /// <summary>A new highest bid: strike the old price, write the new one and who bid it.</summary>
    public void SetBid(long amount, string bidder)
    {
        if (_item is null || _sold is not null || (amount == _price && bidder == _bidder))
            return;
        _oldPrices.Add(_price);
        if (_oldPrices.Count > MaxOldPrices)
            _oldPrices.RemoveAt(0);
        _price = amount;
        _bidder = bidder;
        _swingAge = 0;
        _strikeAge = 0;
        Play("teklif");
        QueueRedraw();
    }

    /// <summary>The hammer falls: press the seal over the item, cut the tag's string.</summary>
    public void ShowSold(string winner, long amount)
    {
        if (_item is null)
            return;
        _sold = (winner, amount);
        _soldAge = 0;
        Play("satildi");
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_item is null)
            return;
        var animating = _introAge < 2 || _swingAge < 1 || _strikeAge < 1 || _soldAge < 1;
        _introAge += delta;
        _swingAge += delta;
        _strikeAge += delta;
        _soldAge += delta;
        if (_item.Rarity == Rarity.Rare && !_sealSoundPlayed && _introAge > 0.45)
        {
            _sealSoundPlayed = true;
            Play("muhur");
        }
        if (animating)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (_item is null)
            return;

        var scale = Mathf.Min(Size.X / DesignWidth, Size.Y / DesignHeight);
        var origin = new Vector2((Size.X - DesignWidth * scale) / 2, (Size.Y - DesignHeight * scale) / 2);
        var intro = Intro();
        var stageOrigin = origin + intro.StageOffset * scale;

        DrawSetTransform(stageOrigin, 0, Vector2.One * scale);
        DrawStage(intro.Alpha);
        DrawContactShadow(intro.Alpha);
        DrawItem(stageOrigin + new Vector2(0, intro.ItemDrop) * scale, scale, intro.Alpha);
        DrawSetTransform(stageOrigin, 0, Vector2.One * scale);
        DrawStageFront(intro);
        DrawSetTransform(origin, 0, Vector2.One * scale);
        if (_sold is null)
            DrawTagString(intro.Alpha);
        DrawTag(origin, scale, intro.Alpha);
        DrawRarityName(stageOrigin, scale, intro);
        if (_sold is { } sold)
            DrawSoldSeal(origin, scale, sold);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    // ---- where things go -------------------------------------------------------------------------------

    /// <summary>The painting's box: inside the case it is smaller so the case's frame shows round it.</summary>
    private static Rect2 ItemBoxFor(Rarity rarity) => rarity switch
    {
        Rarity.Legendary => new Rect2(170, 90, 600, 600),
        Rarity.Epic => new Rect2(130, 70, 660, 660),
        Rarity.Rare => new Rect2(110, 60, 700, 700),
        _ => new Rect2(70, 50, 780, 780),
    };

    // ---- the stage under the item ----------------------------------------------------------------------

    private void DrawStage(float alpha)
    {
        var tint = new Color(1, 1, 1, alpha);
        switch (_item!.Rarity)
        {
            case Rarity.Rare when LinenTexture is not null:
                DrawTextureRect(LinenTexture, new Rect2(30, 10, 860, 820), false, tint);
                break;
            case Rarity.Epic when TrayTexture is not null:
                DrawTextureRect(TrayTexture, new Rect2(16, 6, 900, 840), false, tint);
                break;
            case Rarity.Legendary when CaseTexture is not null:
                DrawTextureRect(CaseTexture, new Rect2(0, 0, 940, 880), false, tint);
                break;
        }
    }

    /// <summary>Things in front of the item: the case's glass and the one pass of light across it.</summary>
    private void DrawStageFront((Vector2 StageOffset, float ItemDrop, float Alpha, float Light) intro)
    {
        if (_item!.Rarity != Rarity.Legendary || GlassTexture is null)
            return;
        DrawTextureRect(GlassTexture, new Rect2(0, 0, 940, 880), false, new Color(1, 1, 1, intro.Alpha));
        if (intro.Light is > 0 and < 1)
        {
            // A single bright band sweeps the glass from left to right.
            var x = Mathf.Lerp(-200, 1000, intro.Light);
            var band = new[] { new Vector2(x, 84), new Vector2(x + 120, 84), new Vector2(x - 160, 726), new Vector2(x - 280, 726) };
            var clipped = Geometry2D.IntersectPolygons(band, new[] { new Vector2(84, 90), new Vector2(856, 80), new Vector2(862, 720), new Vector2(88, 728) });
            foreach (var piece in clipped)
                DrawColoredPolygon(piece, new Color(1, 0.96f, 0.85f, 0.22f * Mathf.Sin(intro.Light * Mathf.Pi)));
        }
    }

    private void DrawContactShadow(float alpha)
    {
        // Hard-edged, not a soft blur (DESIGN.md: no airbrush shadows). It sits right under the painted object.
        var body = _paintedBounds ?? new Rect2(_itemBox.Position + _itemBox.Size * 0.18f, _itemBox.Size * 0.64f);
        var centre = new Vector2(body.GetCenter().X + 12, body.End.Y - 6);
        DrawColoredPolygon(Ellipse(centre, body.Size.X * 0.42f, 22), new Color(0.05f, 0.03f, 0.02f, 0.55f * alpha));
    }

    private void DrawItem(Vector2 origin, float scale, float alpha)
    {
        if (_art is null)
            return;
        DrawSetTransform(origin, 0, Vector2.One * scale);
        DrawTextureRect(_art, _itemBox, false, new Color(1, 1, 1, alpha));
    }

    /// <summary>Where the painting actually has paint, in design units (null: no painting).</summary>
    private static Rect2? PaintedBounds(Texture2D? art, Rect2 box)
    {
        var image = art?.GetImage();
        if (image is null || image.IsEmpty())
            return null;
        if (image.IsCompressed())
            image.Decompress();
        var used = image.GetUsedRect();
        var scale = box.Size.X / image.GetWidth();
        return new Rect2(box.Position + (Vector2)used.Position * scale, (Vector2)used.Size * scale);
    }

    /// <summary>
    /// Where the tag's string is tied: the right-most painted point in the upper half of the painting (the side facing
    /// the tag), so the string always touches the object instead of starting in the air.
    /// </summary>
    private static Vector2? StringAnchor(Texture2D? art, Rect2 box)
    {
        var image = art?.GetImage();
        if (image is null || image.IsEmpty())
            return null;
        if (image.IsCompressed())
            image.Decompress();
        var used = image.GetUsedRect();
        Vector2I? best = null;
        for (var y = used.Position.Y; y < used.Position.Y + used.Size.Y / 2; y += 6)
        {
            for (var x = used.End.X - 1; x > used.Position.X; x -= 3)
            {
                if (image.GetPixel(x, y).A < 0.8f)
                    continue;
                if (best is null || x > best.Value.X)
                    best = new Vector2I(x, y);
                break;
            }
        }
        if (best is null)
            return null;
        var scale = box.Size.X / image.GetWidth();
        // A few pixels inside the outline, so the knot sits on the object.
        return box.Position + new Vector2(best.Value.X - 14, best.Value.Y + 4) * scale;
    }

    // ---- rarity name: tape, beside the seal, small card, brass plate -----------------------------------

    private void DrawRarityName(Vector2 stageOrigin, float scale, (Vector2 StageOffset, float ItemDrop, float Alpha, float Light) intro)
    {
        var name = RarityTable.DisplayName(_item!.Rarity);
        var ink = new Color(Look.Murekkep, intro.Alpha);
        switch (_item.Rarity)
        {
            case Rarity.Rare:
                {
                    // The seal is pressed down once the card has slid in.
                    var press = Mathf.Clamp(((float)_introAge - 0.45f) / 0.15f, 0, 1);
                    if (press <= 0 || SealTexture is null)
                        return;
                    var sealScale = Mathf.Lerp(1.5f, 1f, press) * 0.8f;
                    DrawSetTransform(stageOrigin + new Vector2(150, 740) * scale, -0.2f, Vector2.One * scale * sealScale);
                    DrawTextureRect(SealTexture, new Rect2(-120, -120, 240, 240), false, new Color(1, 1, 1, press));
                    DrawSetTransform(stageOrigin, -0.03f, Vector2.One * scale);
                    DrawString(Look.HandBold, new Vector2(270, 800), name, HorizontalAlignment.Left, -1, 66,
                        new Color(Look.Pas, press));
                    return;
                }
            case Rarity.Epic:
                {
                    // A small linen card tucked into the tray's edge.
                    DrawSetTransform(stageOrigin + new Vector2(110, 742) * scale, -0.05f, Vector2.One * scale);
                    var card = Look.PaperEdge(new Rect2(0, 0, 300, 86), seed: 7);
                    var shadow = new Vector2[card.Length];
                    for (var i = 0; i < card.Length; i++)
                        shadow[i] = card[i] + new Vector2(6, 8);
                    DrawColoredPolygon(shadow, Look.Shadow(0.45f * intro.Alpha));
                    DrawColoredPolygon(card, new Color(Look.Keten, intro.Alpha));
                    DrawPolyline([.. card, card[0]], new Color(Look.KraftKenar, intro.Alpha), 3, antialiased: true);
                    DrawString(Look.HandBold, new Vector2(0, 64), name, HorizontalAlignment.Center, 300, 58, ink);
                    return;
                }
            case Rarity.Legendary:
                {
                    // Engraved into the brass plate at the bottom of the case.
                    DrawSetTransform(stageOrigin, 0, Vector2.One * scale);
                    var plate = new Rect2(312, 758, 322, 80);
                    DrawString(Look.Display, new Vector2(plate.Position.X + 2, plate.Position.Y + 58), name, HorizontalAlignment.Center,
                        plate.Size.X, 48, new Color(Look.Yazi, 0.55f * intro.Alpha));
                    DrawString(Look.Display, new Vector2(plate.Position.X, plate.Position.Y + 56), name, HorizontalAlignment.Center,
                        plate.Size.X, 48, new Color(Look.PirincKoyu, intro.Alpha));
                    return;
                }
            default:
                {
                    var at = stageOrigin + new Vector2(70, 800) * scale;
                    DrawSetTransform(at, -0.06f, Vector2.One * scale * 0.72f);
                    if (TapeTexture is not null)
                        DrawTextureRect(TapeTexture, new Rect2(Vector2.Zero, TapeTexture.GetSize()), false, new Color(1, 1, 1, intro.Alpha));
                    DrawString(Look.HandBold, new Vector2(30, 76), name, HorizontalAlignment.Center, 460, 62, ink);
                    return;
                }
        }
    }

    // ---- the tag ---------------------------------------------------------------------------------------

    private void DrawTagString(float alpha)
    {
        var onItem = _stringAnchor ?? new Vector2(600, 210);
        var sag = new Vector2((onItem.X + TagHole.X) / 2, Mathf.Max(onItem.Y, TagHole.Y) + 40);
        var points = new Vector2[17];
        for (var i = 0; i < points.Length; i++)
        {
            var t = i / (float)(points.Length - 1);
            points[i] = onItem * (1 - t) * (1 - t) + sag * 2 * t * (1 - t) + TagHole * t * t;
        }
        DrawPolyline(points, new Color(Look.Murekkep, 0.8f * alpha), 6, antialiased: true);
        DrawPolyline(points, new Color(Look.Keten, alpha), 3.5f, antialiased: true);
    }

    private void DrawTag(Vector2 origin, float scale, float alpha)
    {
        var swing = _swingAge < 1 ? SwingAngle * Mathf.Sin((float)_swingAge * 18) * Mathf.Exp(-(float)_swingAge * 6) : 0f;
        var hole = TagHole;
        var angle = TagAngle + swing;
        if (_sold is not null)
        {
            // String cut: the tag drops to the stall and lies there, crooked.
            var t = EaseOut(Mathf.Clamp((float)_soldAge / 0.45f, 0, 1));
            hole = TagHole.Lerp(new Vector2(840, 470), t);
            angle = Mathf.Lerp(TagAngle, FallenTagAngle, t);
        }
        DrawSetTransform(origin + hole * scale, angle, Vector2.One * scale * TagScale);
        var topLeft = -TagHoleInTexture;
        if (TagTexture is not null)
            DrawTextureRect(TagTexture, new Rect2(topLeft, TagTexture.GetSize()), false, new Color(1, 1, 1, alpha));
        else
            DrawRect(new Rect2(topLeft, new Vector2(360, 460)), new Color(Look.Kraft, alpha));

        var ink = new Color(Look.Murekkep, alpha);
        var left = topLeft.X + 20;
        const float width = 320;
        if (_bidder is null)
        {
            DrawString(Look.HandBold, new Vector2(left, topLeft.Y + 260), $"{_price}", HorizontalAlignment.Center, width, 120, ink);
            DrawString(Look.Hand, new Vector2(left, topLeft.Y + 320), "Altın’dan", HorizontalAlignment.Center, width, 46, ink);
            return;
        }

        // Struck-through older prices, oldest on top; the newest strike draws itself in.
        for (var i = 0; i < _oldPrices.Count; i++)
        {
            var y = topLeft.Y + 170 + i * 62;
            var text = $"{_oldPrices[i]}";
            DrawString(Look.Hand, new Vector2(left, y), text, HorizontalAlignment.Center, width, 60, new Color(ink, 0.7f * alpha));
            var textWidth = Look.Hand.GetStringSize(text, HorizontalAlignment.Left, -1, 60).X;
            var from = new Vector2(left + (width - textWidth) / 2 - 10, y - 18);
            var progress = i == _oldPrices.Count - 1 ? Mathf.Clamp((float)_strikeAge / 0.3f, 0, 1) : 1f;
            DrawLine(from, from + new Vector2((textWidth + 20) * progress, -6 * progress), new Color(Look.Pas, alpha), 7, antialiased: true);
        }
        DrawString(Look.HandBold, new Vector2(left, topLeft.Y + 340), $"{_price}", HorizontalAlignment.Center, width, 104, ink);
        DrawString(Look.Hand, new Vector2(left, topLeft.Y + 400), $"@{Short(_bidder, 13)}", HorizontalAlignment.Center, width, 40, ink);
    }

    // ---- sold ------------------------------------------------------------------------------------------

    private void DrawSoldSeal(Vector2 origin, float scale, (string Winner, long Amount) sold)
    {
        // Pressed once (0.25 s): lands a little big and settles. No flash, no shake.
        var t = Mathf.Clamp((float)_soldAge / 0.25f, 0, 1);
        var press = Mathf.Lerp(1.25f, 1f, EaseOut(t));
        var centre = (_paintedBounds?.GetCenter() ?? _itemBox.GetCenter()) + new Vector2(0, 30);
        DrawSetTransform(origin + centre * scale, -0.14f, Vector2.One * scale * press);
        var alpha = Mathf.Clamp((float)_soldAge / 0.08f, 0, 1);
        if (SoldTexture is not null)
            DrawTextureRect(SoldTexture, new Rect2(-310, -210, 620, 420), false, new Color(1, 1, 1, alpha));
        // "SATILDI" is the stamp's own lettering: the one place capitals are allowed (DESIGN.md).
        // Pressed into the wax, not printed on it: dark letters with a thin lit lower edge (light from top left).
        Embossed(Look.Display, new Vector2(-240, -42), "SATILDI", 96, alpha);
        Embossed(Look.HandBold, new Vector2(-240, 36), $"@{Short(sold.Winner, 16)}", 58, alpha);
        Embossed(Look.HandBold, new Vector2(-240, 98), $"{sold.Amount} Altın", 48, alpha);
    }

    private void Embossed(Font font, Vector2 at, string text, int size, float alpha)
    {
        DrawString(font, at + new Vector2(2, 3), text, HorizontalAlignment.Center, 480, size, new Color(Look.Muhur.Lightened(0.45f), 0.85f * alpha));
        DrawString(font, at, text, HorizontalAlignment.Center, 480, size, new Color(Look.Muhur.Darkened(0.45f), alpha));
    }

    // ---- entrances -------------------------------------------------------------------------------------

    /// <summary>
    /// Sıradan: put down from a little height, one small bounce (0.4 s). Nadir: the linen card slides in from the left,
    /// then the seal is pressed (0.6 s). Destansı: the tray slides up from below (0.7 s). Efsanevi: the case appears,
    /// one band of light crosses its glass (1.2 s).
    /// </summary>
    private (Vector2 StageOffset, float ItemDrop, float Alpha, float Light) Intro()
    {
        var age = (float)Math.Min(_introAge, 10);
        switch (_item!.Rarity)
        {
            case Rarity.Rare:
                {
                    var t = EaseOut(Mathf.Clamp(age / 0.45f, 0, 1));
                    return (new Vector2(-700 * (1 - t), 0), 0, Mathf.Clamp(age / 0.15f, 0, 1), 0);
                }
            case Rarity.Epic:
                {
                    var t = EaseOut(Mathf.Clamp(age / 0.7f, 0, 1));
                    return (new Vector2(0, 520 * (1 - t)), 0, Mathf.Clamp(age / 0.2f, 0, 1), 0);
                }
            case Rarity.Legendary:
                return (Vector2.Zero, 0, Mathf.Clamp(age / 0.3f, 0, 1), Mathf.Clamp((age - 0.5f) / 0.7f, 0, 1));
            default:
                {
                    var t = Mathf.Clamp(age / 0.4f, 0, 1);
                    return (Vector2.Zero, -90 * (1 - BounceOut(t)), Mathf.Clamp(age / 0.12f, 0, 1), 0);
                }
        }
    }

    private static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);

    private static float BounceOut(float t)
    {
        // A single soft bounce, not a cartoon spring.
        if (t < 0.7f)
        {
            var u = t / 0.7f;
            return u * u;
        }
        var v = (t - 0.85f) / 0.15f;
        return 1 - 0.06f * (1 - v * v);
    }

    // ---- helpers ---------------------------------------------------------------------------------------

    private void Play(string name)
    {
        if (_sound is null || !IsInsideTree())
            return;
        var stream = ResourceLoader.Exists($"res://audio/{name}.wav") ? GD.Load<AudioStream>($"res://audio/{name}.wav") : null;
        if (stream is null)
            return;
        _sound.Stream = stream;
        _sound.Play();
    }

    private static string Short(string text, int max) => text.Length > max ? text[..(max - 1)] + "…" : text;

    private static Vector2[] Ellipse(Vector2 centre, float rx, float ry)
    {
        var points = new Vector2[40];
        for (var i = 0; i < points.Length; i++)
        {
            var a = Mathf.Tau * i / points.Length;
            // A painted blot, not a perfect ellipse: the edge wanders a little (fixed, so it never wobbles).
            var wander = 1 + 0.06f * Mathf.Sin(3 * a + 1.3f) + 0.035f * Mathf.Sin(7 * a + 0.4f);
            points[i] = centre + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry) * wander;
        }
        return points;
    }
}
