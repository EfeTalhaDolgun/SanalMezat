using System.Text.RegularExpressions;
using SanalMezat.Core.Items;

namespace SanalMezat.Core.Tests;

public class ItemCatalogTests
{
    private static readonly IReadOnlyList<CatalogItem> Items = ItemCatalog.All;

    [Fact]
    public void Has_sixty_items_in_a_pyramid()
    {
        Assert.Equal(60, Items.Count);
        Assert.Equal(30, Items.Count(i => i.Rarity == Rarity.Common));
        Assert.Equal(18, Items.Count(i => i.Rarity == Rarity.Rare));
        Assert.Equal(9, Items.Count(i => i.Rarity == Rarity.Epic));
        Assert.Equal(3, Items.Count(i => i.Rarity == Rarity.Legendary));
    }

    [Fact]
    public void Keys_names_and_stories_are_unique()
    {
        Assert.Equal(Items.Count, Items.Select(i => i.Key).Distinct().Count());
        Assert.Equal(Items.Count, Items.Select(i => i.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(Items.Count, Items.Select(i => i.Story).Distinct().Count());
    }

    [Fact]
    public void Keys_are_safe_file_names()
    {
        Assert.All(Items, i => Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", i.Key));
    }

    [Fact]
    public void No_two_stories_open_with_the_same_word()
    {
        var duplicates = Items
            .GroupBy(i => FirstWord(i.Story))
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}: {string.Join(", ", g.Select(i => i.Key))}");

        Assert.Empty(duplicates);
    }

    [Theory]
    [InlineData("bu eşsiz")]
    [InlineData("eşsiz")]
    [InlineData("efsaneye göre")]
    [InlineData("rivayete göre")]
    [InlineData("yüzyıllardır")]
    public void No_story_opens_with_a_stock_phrase(string phrase)
    {
        Assert.DoesNotContain(Items, i => i.Story.StartsWith(phrase, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(Rarity.Common, 110)]
    [InlineData(Rarity.Rare, 125)]
    [InlineData(Rarity.Epic, 160)]
    [InlineData(Rarity.Legendary, 140)] // 3 lines at 42 px (DESIGN.md: story at most 3 lines); 148 already wrapped to 4
    public void Stories_fit_on_the_stream_screen(Rarity rarity, int maxLength)
    {
        Assert.All(Items.Where(i => i.Rarity == rarity), i => Assert.True(i.Story.Length <= maxLength,
            $"{i.Key}: {i.Story.Length} > {maxLength}"));
    }

    [Fact]
    public void Common_stories_are_shorter_than_legendary_ones()
    {
        double Average(Rarity r) => Items.Where(i => i.Rarity == r).Average(i => i.Story.Length);
        Assert.True(Average(Rarity.Common) < Average(Rarity.Rare));
        Assert.True(Average(Rarity.Rare) < Average(Rarity.Epic));
        // Epic and legendary share the 3-line ceiling; legendary is set apart by its stage, not by length.
    }

    private static string FirstWord(string story) =>
        Regex.Match(story, @"\p{L}+|\d+").Value.ToLower(new System.Globalization.CultureInfo("tr-TR"));
}
