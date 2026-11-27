namespace SanalMezat.Core.Items;

/// <summary>How an item's surface is drawn.</summary>
public enum Finish { Plain, Metal, Glass, Glow, Rust, Wood, Shadow }

/// <summary>Colours as lowercase "rrggbb" hex, so Core stays engine-independent.</summary>
public sealed record ItemPalette(string Primary, string Secondary, Finish Finish);

/// <summary>
/// An item's look comes from its name: the leading adjective ("Mor", "Buzdan", "Alevli"...)
/// sets the colours and finish, the icon key sets the shape. Nothing is stored, so items won
/// before this existed get the same look.
/// </summary>
public static class ItemLooks
{
    public static readonly ItemPalette Default = new("c8c8c8", "888888", Finish.Plain);

    private static readonly (string Adjective, ItemPalette Palette)[] Palettes = Ordered(new Dictionary<string, ItemPalette>
    {
        ["Kadim"] = new("b08d57", "6b5532", Finish.Metal),
        ["Paslı"] = new("a0522d", "5c3317", Finish.Rust),
        ["Parıltılı"] = new("ffe27a", "fff6c8", Finish.Glow),
        ["Unutulmuş"] = new("8c8c9c", "55556a", Finish.Plain),
        ["Gümüş"] = new("d8dde6", "8f98a8", Finish.Metal),
        ["Bakır"] = new("c87533", "7a4420", Finish.Metal),
        ["Kristal"] = new("bfefff", "7fd4f0", Finish.Glass),
        ["Gölgeli"] = new("4b3f72", "241d3d", Finish.Shadow),
        ["Buzdan"] = new("a8e4ff", "e8f8ff", Finish.Glass),
        ["Alevli"] = new("ff7a1a", "ffd23f", Finish.Glow),
        ["Kayıp"] = new("7d8a99", "4a5563", Finish.Plain),
        ["Gizemli"] = new("7b4fd6", "3b2470", Finish.Glow),
        ["Yorgun"] = new("a39a8a", "6e665a", Finish.Plain),
        ["Neşeli"] = new("ffcf3d", "ff7aa8", Finish.Plain),
        ["Yıldızlı"] = new("2b3a8c", "ffe27a", Finish.Glow),
        ["Ay Işıklı"] = new("d6e4ff", "9fb4e8", Finish.Glow),
        ["Fırtınalı"] = new("4f6d8f", "bcd3ea", Finish.Plain),
        ["Sessiz"] = new("9aa7b5", "66727f", Finish.Plain),
        ["Çatlak"] = new("9c8f80", "5e5348", Finish.Rust),
        ["Sihirli"] = new("b46bff", "5ce1e6", Finish.Glow),
        ["Rüzgârlı"] = new("9fe0c9", "e3fff4", Finish.Plain),
        ["Zümrüt"] = new("1fbf6b", "0d6b3b", Finish.Glass),
        ["Yakut"] = new("e0245e", "7a0f30", Finish.Glass),
        ["Obsidyen"] = new("2a2433", "6a5a8a", Finish.Glass),
        ["Bilge"] = new("6b8e5a", "d8c99b", Finish.Plain),
        ["Şakacı"] = new("ff8c42", "5bc0eb", Finish.Plain),
        ["Uykucu"] = new("8e7cc3", "c9bce8", Finish.Plain),
        ["Dev"] = new("8a6a4a", "c2a37a", Finish.Plain),
        ["Minik"] = new("ffb3c7", "fff0f4", Finish.Plain),
        ["Efsunlu"] = new("d14fd1", "4fd1c5", Finish.Glow),
        ["Yaldızlı"] = new("f2c14e", "b8862b", Finish.Metal),
        ["Tozlu"] = new("b5a58c", "857660", Finish.Plain),
        ["Sisli"] = new("c7ced6", "8f99a3", Finish.Plain),
        ["Şimşekli"] = new("ffe600", "5b6cff", Finish.Glow),
        ["Kızıl"] = new("d7263d", "7a1020", Finish.Plain),
        ["Mavi"] = new("2f80ed", "163f78", Finish.Plain),
        ["Mor"] = new("8e44ad", "4a1f5e", Finish.Plain),
        ["Kadife"] = new("8b1e3f", "4d0f22", Finish.Plain),
        ["Demir"] = new("7d858f", "474d55", Finish.Metal),
        ["Tahta"] = new("a9744f", "5e3d26", Finish.Wood),
    });

    public static ItemPalette PaletteFor(string itemName)
    {
        foreach (var (adjective, palette) in Palettes)
        {
            if (itemName.StartsWith(adjective, StringComparison.Ordinal)
                && (itemName.Length == adjective.Length || itemName[adjective.Length] == ' '))
                return palette;
        }
        return Default;
    }

    // Longest first, so "Ay Işıklı" is checked before any shorter adjective.
    private static (string, ItemPalette)[] Ordered(Dictionary<string, ItemPalette> palettes) =>
        palettes.OrderByDescending(p => p.Key.Length).Select(p => (p.Key, p.Value)).ToArray();
}
