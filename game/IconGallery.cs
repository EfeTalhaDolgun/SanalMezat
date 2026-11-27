using System.Collections.Generic;
using System.Linq;
using Godot;
using SanalMezat.Core.Items;

namespace SanalMezat.Game;

/// <summary>
/// Every icon the item generator can produce, each in a different colour/finish, for checking the
/// artwork. Start the game with "-- --galeri" to see it; it never touches the database.
/// </summary>
public partial class IconGallery : Control
{
    private const int Columns = 6;
    private const float Cell = 170f;

    private readonly List<(string Icon, string Name)> _entries = new();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var generator = new ItemGenerator(seed: 1);
        var icons = new SortedDictionary<string, string>();
        for (var i = 0; i < 5000 && icons.Count < 60; i++)
        {
            var item = generator.Next();
            icons.TryAdd(item.IconKey, item.Name);
        }
        var known = ItemIconPainter.KnownIcons.ToHashSet();
        foreach (var missing in icons.Keys.Where(k => !known.Contains(k)))
            GD.PushWarning($"İkonu çizilmemiş eşya türü: {missing}");
        _entries.AddRange(icons.Select(p => (p.Key, p.Value)));
    }

    /// <summary>One card per rarity, side by side, to compare frames, light and entrance.</summary>
    public static Control RarityCards()
    {
        var grid = new GridContainer { Columns = 2 };
        grid.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var samples = new[]
        {
            ("Paslı Anahtar", "key", Rarity.Common),
            ("Mavi Pusula", "compass", Rarity.Rare),
            ("Sihirli Küre «Rüya Kapısı»", "orb", Rarity.Epic),
            ("Yaldızlı Taç «Buz Tacı»", "crown", Rarity.Legendary),
        };
        foreach (var (name, icon, rarity) in samples)
        {
            var card = new ItemCard { CustomMinimumSize = new Vector2(530, 560) };
            grid.AddChild(card);
            card.ShowItem(new AuctionItem(name, name, rarity, "", icon,
                RarityTable.StartingPrice(rarity), RarityTable.Duration(rarity)));
        }
        return grid;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("0d1018"));
        var font = ThemeDB.FallbackFont;
        for (var i = 0; i < _entries.Count; i++)
        {
            var (icon, name) = _entries[i];
            var origin = new Vector2(20 + i % Columns * Cell, 20 + i / Columns * (Cell + 30));
            DrawRect(new Rect2(origin, new Vector2(Cell - 10, Cell - 10)), new Color("161a26"));
            DrawSetTransform(origin + new Vector2(Cell / 2 - 5, Cell / 2 - 5), 0, Vector2.One * 1.3f);
            ItemIconPainter.Paint(this, icon, ItemLooks.PaletteFor(name));
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            DrawString(font, origin + new Vector2(0, Cell + 8), $"{icon} · {name}", HorizontalAlignment.Left, Cell - 10, 14);
        }
    }
}
