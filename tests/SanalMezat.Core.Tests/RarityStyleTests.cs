using SanalMezat.Core.Items;

namespace SanalMezat.Core.Tests;

public class RarityStyleTests
{
    private static readonly Rarity[] Ascending = Enum.GetValues<Rarity>();

    [Fact]
    public void Rarer_items_never_look_plainer()
    {
        var styles = Ascending.Select(RarityStyles.For).ToList();
        for (var i = 1; i < styles.Count; i++)
        {
            Assert.True(styles[i].FrameWidth >= styles[i - 1].FrameWidth);
            Assert.True(styles[i].GlowStrength >= styles[i - 1].GlowStrength);
            Assert.True(styles[i].Particles >= styles[i - 1].Particles);
            Assert.True(styles[i].Intro >= styles[i - 1].Intro);
        }
    }

    [Fact]
    public void Common_items_are_plain()
    {
        var style = RarityStyles.For(Rarity.Common);
        Assert.Equal(0, style.GlowStrength);
        Assert.False(style.Rays);
        Assert.Equal(0, style.Particles);
        Assert.Equal(CardIntro.Fade, style.Intro);
    }

    [Fact]
    public void Legendary_items_get_everything()
    {
        var style = RarityStyles.For(Rarity.Legendary);
        Assert.True(style.Rays);
        Assert.True(style.Particles > 0);
        Assert.Equal(CardIntro.Burst, style.Intro);
        Assert.True(style.Pulse);
        Assert.Contains("EFSANEVİ", style.Label);
    }

    [Theory]
    [InlineData(Rarity.Common, "c8c8c8")]
    [InlineData(Rarity.Rare, "4da3ff")]
    [InlineData(Rarity.Epic, "b46bff")]
    [InlineData(Rarity.Legendary, "ffb020")]
    public void Each_rarity_has_its_colour(Rarity rarity, string colour)
    {
        Assert.Equal(colour, RarityStyles.For(rarity).Colour);
    }

    [Fact]
    public void Labels_match_the_rarity_names()
    {
        foreach (var rarity in Ascending)
            Assert.Contains(RarityTable.DisplayName(rarity).ToUpper(new System.Globalization.CultureInfo("tr-TR")),
                RarityStyles.For(rarity).Label);
    }
}
