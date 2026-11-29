using SanalMezat.Core.Items;

namespace SanalMezat.Core.Tests;

/// <summary>Every catalog item ships with its source drawing and the rendered picture the game shows.</summary>
public class ItemArtworkTests
{
    private static readonly string Root = FindRepoRoot();

    public static TheoryData<string> Keys()
    {
        var data = new TheoryData<string>();
        foreach (var item in ItemCatalog.All)
            data.Add(item.Key);
        return data;
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void Item_has_a_source_drawing(string key) =>
        Assert.True(File.Exists(Path.Combine(Root, "art", "items", $"{key}.svg")), $"art/items/{key}.svg eksik");

    [Theory]
    [MemberData(nameof(Keys))]
    public void Item_has_a_rendered_1024_png(string key)
    {
        var path = Path.Combine(Root, "game", "art", "items", $"{key}.png");
        Assert.True(File.Exists(path), $"game/art/items/{key}.png eksik (python art/build.py {key})");

        // PNG header: 8-byte signature, then the IHDR chunk with width and height (big-endian) at bytes 16..23.
        var header = new byte[24];
        using (var stream = File.OpenRead(path))
            stream.ReadExactly(header);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, header[..4]);
        Assert.Equal(1024, ReadBigEndian(header, 16));
        Assert.Equal(1024, ReadBigEndian(header, 20));
    }

    [Fact]
    public void No_orphan_drawings()
    {
        var keys = ItemCatalog.All.Select(i => i.Key).ToHashSet();
        var orphans = Directory.GetFiles(Path.Combine(Root, "art", "items"), "*.svg")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(k => !keys.Contains(k!));
        Assert.Empty(orphans);
    }

    private static int ReadBigEndian(byte[] bytes, int offset) =>
        bytes[offset] << 24 | bytes[offset + 1] << 16 | bytes[offset + 2] << 8 | bytes[offset + 3];

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SanalMezat.slnx")))
                return dir.FullName;
        }
        throw new InvalidOperationException("Repo kökü (SanalMezat.slnx) bulunamadı.");
    }
}
