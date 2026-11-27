using SanalMezat.Core.Items;

namespace SanalMezat.Core.Tests;

public class ItemLooksTests
{
    [Theory]
    [InlineData("Mor Muska", "8e44ad", Finish.Plain)]
    [InlineData("Kızıl Miğfer", "d7263d", Finish.Plain)]
    [InlineData("Buzdan Kalkan «Buz Tacı»", "a8e4ff", Finish.Glass)]
    [InlineData("Alevli Kılıç", "ff7a1a", Finish.Glow)]
    [InlineData("Paslı Anahtar", "a0522d", Finish.Rust)]
    [InlineData("Gümüş Yüzük", "d8dde6", Finish.Metal)]
    [InlineData("Tahta Yay", "a9744f", Finish.Wood)]
    [InlineData("Gölgeli Maske", "4b3f72", Finish.Shadow)]
    public void Adjective_sets_colour_and_finish(string name, string primary, Finish finish)
    {
        var palette = ItemLooks.PaletteFor(name);

        Assert.Equal(primary, palette.Primary);
        Assert.Equal(finish, palette.Finish);
    }

    [Fact]
    public void Two_word_adjectives_win_over_shorter_matches()
    {
        Assert.Equal("d6e4ff", ItemLooks.PaletteFor("Ay Işıklı Fener").Primary);
    }

    [Fact]
    public void Adjective_must_be_a_whole_word()
    {
        // "Mor" must not match "Morfin...", "Dev" must not match "Devasa..."
        Assert.Equal(ItemLooks.Default, ItemLooks.PaletteFor("Morumsu Küre"));
        Assert.Equal(ItemLooks.Default, ItemLooks.PaletteFor("Devasa Çekiç"));
    }

    [Fact]
    public void Unknown_names_get_the_neutral_default()
    {
        Assert.Equal(ItemLooks.Default, ItemLooks.PaletteFor("Bilinmeyen Eşya"));
        Assert.Equal(ItemLooks.Default, ItemLooks.PaletteFor(""));
    }

    [Fact]
    public void Every_generated_item_gets_its_own_colour()
    {
        var generator = new ItemGenerator(seed: 11);
        var items = Enumerable.Range(0, 600).Select(_ => generator.Next()).ToList();

        Assert.All(items, item => Assert.NotEqual(ItemLooks.Default, ItemLooks.PaletteFor(item.Name)));
    }

    [Fact]
    public void Colours_are_six_digit_hex()
    {
        var generator = new ItemGenerator(seed: 5);
        foreach (var palette in Enumerable.Range(0, 300).Select(_ => ItemLooks.PaletteFor(generator.Next().Name)).Append(ItemLooks.Default))
        {
            Assert.Matches("^[0-9a-f]{6}$", palette.Primary);
            Assert.Matches("^[0-9a-f]{6}$", palette.Secondary);
        }
    }
}
