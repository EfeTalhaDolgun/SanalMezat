using SanalMezat.Core.Moderation;

namespace SanalMezat.Core.Tests;

/// <summary>Guards the real blocklist shipped with the game against false positives.</summary>
public class ShippedBlocklistTests
{
    private static readonly ContentFilter Filter = ContentFilter.FromLines(File.ReadAllLines(FindBlocklist()));

    [Theory]
    [InlineData("merhaba herkese")]
    [InlineData("şikayetim yok")]
    [InlineData("amca")]
    [InlineData("kampanya")]
    [InlineData("ananas")]
    [InlineData("tamam")]
    [InlineData("ibrahim")]
    [InlineData("kartal34")]
    [InlineData("cayci_hasan")]
    [InlineData("pixel_ayse")]
    [InlineData("efsane_mert")]
    [InlineData("Kasımpaşa")]
    [InlineData("sikke koleksiyonu")]
    public void Common_names_and_words_are_not_blocked(string text) =>
        Assert.True(Filter.IsClean(text), $"'{text}' yanlışlıkla engellendi");

    private static string FindBlocklist()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "game", "moderation", "blocklist.txt");
            if (File.Exists(candidate))
                return candidate;
        }
        throw new FileNotFoundException("game/moderation/blocklist.txt bulunamadı");
    }
}
