using System;
using System.Collections.Generic;
using Godot;
using SanalMezat.Core.Items;

namespace SanalMezat.Game;

/// <summary>
/// The item's picture on the stream: a card with the drawn icon, framed and lit by rarity
/// (frame, glow, light rays, sparkles, entrance animation). Everything is drawn in code.
/// </summary>
public partial class ItemCard : Control
{
    private const float CardSize = 500f;
    private const float IconScale = 3.3f; // icon box is 100 units
    private const int FontSize = 34;

    private AuctionItem? _item;
    private ItemPalette _palette = ItemLooks.Default;
    private RarityStyle _style = RarityStyles.For(Rarity.Common);
    private Color _colour = Colors.White;
    private double _time;
    private double _introAge = double.MaxValue;
    private readonly List<Spark> _sparks = new();
    private readonly Random _random = new(7);

    private struct Spark
    {
        public Vector2 Position;
        public float Speed;
        public float Size;
        public float Phase;
    }

    public override void _Ready()
    {
        if (CustomMinimumSize == Vector2.Zero)
            CustomMinimumSize = new Vector2(0, CardSize + 20);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Shows an item. The entrance animation plays only when the item changes.</summary>
    public void ShowItem(AuctionItem item)
    {
        if (_item?.Id == item.Id)
            return;
        _item = item;
        _palette = ItemLooks.PaletteFor(item.Name);
        _style = RarityStyles.For(item.Rarity);
        _colour = new Color(_style.Colour);
        _introAge = 0;
        _sparks.Clear();
        for (var i = 0; i < _style.Particles; i++)
            _sparks.Add(NewSpark(randomHeight: true));
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_item is null)
            return;
        _time += delta;
        _introAge += delta;
        for (var i = 0; i < _sparks.Count; i++)
        {
            var spark = _sparks[i];
            spark.Position.Y -= spark.Speed * (float)delta;
            _sparks[i] = spark.Position.Y < -CardSize / 2 ? NewSpark(randomHeight: false) : spark;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_item is null)
            return;

        var (scale, offset, alpha, flash) = Intro();
        // Drawn at CardSize, then fitted to the space the layout gives the card.
        scale *= Mathf.Min(1f, Mathf.Min(Size.X, Size.Y) / (CardSize + 20));
        var centre = Size / 2 + offset;
        DrawSetTransform(centre, 0, Vector2.One * scale);
        var half = CardSize / 2;
        var cardRect = new Rect2(-half, -half, CardSize, CardSize);

        // Card body; rarity colour as border, its glow as shadow.
        var box = new StyleBoxFlat
        {
            BgColor = new Color("161a26", alpha),
            BorderColor = new Color(_colour, alpha),
            ShadowColor = new Color(_colour, 0.55f * _style.GlowStrength * alpha),
            ShadowSize = (int)(34 * _style.GlowStrength),
        };
        box.SetBorderWidthAll(_style.FrameWidth);
        box.SetCornerRadiusAll(32);
        DrawStyleBox(box, cardRect);

        var iconCentre = new Vector2(0, 20);
        if (_style.Rays)
            DrawRays(iconCentre, half - 20, alpha);
        for (var r = 190f; r > 40f; r -= 15f)
        {
            if (_style.GlowStrength > 0)
                DrawCircle(iconCentre, r, new Color(_colour, 0.035f * _style.GlowStrength * alpha));
        }

        DrawSetTransform(centre + iconCentre * scale, 0, Vector2.One * scale * IconScale);
        ItemIconPainter.Paint(this, _item.IconKey, _palette);

        DrawSetTransform(centre, 0, Vector2.One * scale);
        foreach (var spark in _sparks)
        {
            var twinkle = 0.5f + 0.5f * Mathf.Sin((float)_time * 4 + spark.Phase);
            ItemIconPainter.Sparkle(this, spark.Position, spark.Size * (0.6f + 0.4f * twinkle),
                new Color(_colour.Lightened(0.4f), 0.9f * twinkle * alpha));
        }
        DrawBadge(half, alpha);

        if (flash > 0)
            DrawStyleBox(new StyleBoxFlat
            {
                BgColor = new Color(1, 1, 1, flash),
                CornerRadiusTopLeft = 32,
                CornerRadiusTopRight = 32,
                CornerRadiusBottomLeft = 32,
                CornerRadiusBottomRight = 32
            }, cardRect);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    private void DrawRays(Vector2 at, float length, float alpha)
    {
        const int rays = 12;
        var turn = (float)_time * 0.25f;
        var colour = new Color(_colour, 0.11f * _style.GlowStrength * alpha);
        for (var i = 0; i < rays; i++)
        {
            var a = turn + Mathf.Tau * i / rays;
            var spread = Mathf.Pi / rays * 0.55f;
            DrawColoredPolygon(
            [
                at,
                at + new Vector2(Mathf.Cos(a - spread), Mathf.Sin(a - spread)) * length,
                at + new Vector2(Mathf.Cos(a + spread), Mathf.Sin(a + spread)) * length,
            ], colour);
        }
    }

    private void DrawBadge(float half, float alpha)
    {
        var font = ThemeDB.FallbackFont;
        var pulse = _style.Pulse ? 0.75f + 0.25f * Mathf.Sin((float)_time * 5) : 1f;
        var size = (int)(FontSize * (_style.Pulse ? 1 + 0.06f * Mathf.Sin((float)_time * 5) : 1));
        var colour = new Color(_colour.Lightened(0.15f * pulse), alpha);
        var top = -half + 22;
        var pill = new StyleBoxFlat { BgColor = new Color("0d1018", 0.85f * alpha), BorderColor = colour };
        pill.SetBorderWidthAll(2);
        pill.SetCornerRadiusAll(22);
        DrawStyleBox(pill, new Rect2(-170, top, 340, 50));
        DrawString(font, new Vector2(-170, top + 37), _style.Label, HorizontalAlignment.Center, 340, size, colour);
    }

    /// <summary>Scale, offset, opacity and white flash for the current moment of the entrance.</summary>
    private (float Scale, Vector2 Offset, float Alpha, float Flash) Intro()
    {
        var age = (float)Math.Min(_introAge, 10);
        switch (_style.Intro)
        {
            case CardIntro.Fade:
                {
                    var t = Mathf.Clamp(age / 0.4f, 0, 1);
                    return (1, Vector2.Zero, t, 0);
                }
            case CardIntro.Slide:
                {
                    var t = EaseOut(Mathf.Clamp(age / 0.5f, 0, 1));
                    return (1, new Vector2(-600 * (1 - t), 0), Mathf.Clamp(age / 0.3f, 0, 1), 0);
                }
            case CardIntro.Grow:
                {
                    var t = Mathf.Clamp(age / 0.6f, 0, 1);
                    return (0.3f + 0.7f * EaseOutBack(t), Vector2.Zero, Mathf.Clamp(age / 0.25f, 0, 1), 0);
                }
            default: // Burst: white flash, card lands big and settles, short shake
                {
                    var flash = Mathf.Clamp(1 - age / 0.5f, 0, 1) * 0.85f;
                    var t = Mathf.Clamp((age - 0.15f) / 0.9f, 0, 1);
                    var scale = Mathf.Lerp(1.35f, 1f, EaseOut(t));
                    var shake = age < 0.9f ? new Vector2(Mathf.Sin(age * 70) * 10 * (1 - age / 0.9f), 0) : Vector2.Zero;
                    return (scale, shake, Mathf.Clamp(age / 0.15f, 0, 1), flash);
                }
        }
    }

    private static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f, c3 = c1 + 1;
        return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
    }

    private Spark NewSpark(bool randomHeight)
    {
        var half = CardSize / 2 - 30;
        return new Spark
        {
            Position = new Vector2((float)(_random.NextDouble() * 2 - 1) * half,
                randomHeight ? (float)(_random.NextDouble() * 2 - 1) * half : half),
            Speed = 25 + (float)_random.NextDouble() * 45,
            Size = 4 + (float)_random.NextDouble() * 6,
            Phase = (float)_random.NextDouble() * Mathf.Tau,
        };
    }
}
