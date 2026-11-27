using SanalMezat.Core.Moderation;

namespace SanalMezat.Core.Tests;

public class ContentFilterTests
{
    // Placeholder words keep the tests free of real profanity.
    private readonly ContentFilter _filter = new(["kotu", "çirkin"]);

    [Theory]
    [InlineData("merhaba herkese")]
    [InlineData("!500")]
    [InlineData("kartal34")]
    public void Clean_text_passes(string text) => Assert.True(_filter.IsClean(text));

    [Theory]
    [InlineData("kotu")]
    [InlineData("KOTU adam")]
    [InlineData("k0tu")]
    [InlineData("k.o.t.u")]
    [InlineData("k o t u")]
    [InlineData("koooootuuu")]
    [InlineData("xx_kotu_xx")]
    [InlineData("ÇİRKİN")]
    [InlineData("cirkin")]
    [InlineData("ç1rk1n")]
    public void Blocked_words_are_caught_through_common_evasions(string text) =>
        Assert.False(_filter.IsClean(text));

    [Theory]
    [InlineData("kоtu")]          // Cyrillic о
    [InlineData("котu")] // Cyrillic к, о, т
    [InlineData("ｋｏｔｕ")]             // fullwidth
    [InlineData("kótù")]               // accents
    public void Lookalike_characters_do_not_bypass_the_filter(string text) =>
        Assert.False(_filter.IsClean(text));

    [Fact]
    public void Unknown_non_latin_letters_are_treated_as_unsafe()
    {
        Assert.False(_filter.IsClean("\u0436\u0436\u0436")); // жжж: cannot be checked, so not shown
    }

    [Theory]
    [InlineData("ab\U00010400\U00010401")] // Deseret letters (outside the BMP, surrogate pairs)
    [InlineData("ab\uD800cd")]             // unpaired surrogate
    public void Supplementary_plane_letters_and_broken_text_are_unsafe(string text) =>
        Assert.False(_filter.IsClean(text));

    [Theory]
    [InlineData("site.c\u043Em")]           // Cyrillic о in "com"
    [InlineData("www.s\u0456te")]           // Cyrillic і after www
    [InlineData("htt\u0440s://x")]          // Cyrillic р in https
    [InlineData("ＷＷＷ.site")]              // fullwidth www
    public void Look_alike_letters_do_not_bypass_the_link_filter(string text) =>
        Assert.False(_filter.IsClean(text));

    [Theory]
    [InlineData("kartal 🦅")]
    [InlineData("Gümüş Çağrı Öztürk")]
    [InlineData("café")]
    public void Emoji_turkish_and_accented_latin_names_stay_clean(string text) =>
        Assert.True(_filter.IsClean(text));

    [Theory]
    [InlineData("bak http://site.example")]
    [InlineData("www.site.example")]
    [InlineData("site.com")]
    [InlineData("site．com")]
    [InlineData("site。com")]
    [InlineData("site . com")]
    public void Links_are_blocked(string text) => Assert.False(_filter.IsClean(text));

    [Fact]
    public void Clean_display_name_is_kept()
    {
        Assert.Equal("kartal34", _filter.SafeDisplayName("u1", "kartal34"));
    }

    [Fact]
    public void Offensive_display_name_is_masked_stably()
    {
        var masked = _filter.SafeDisplayName("user-123", "kotu_adam");

        Assert.StartsWith("izleyici-", masked);
        Assert.Equal(masked, _filter.SafeDisplayName("user-123", "kotu_adam"));
        Assert.DoesNotContain("kotu", masked);
    }

    [Fact]
    public void Blocklist_file_format_ignores_comments_and_blank_lines()
    {
        var filter = ContentFilter.FromLines(["# yorum", "", "  kotu  "]);

        Assert.False(filter.IsClean("kotu"));
        Assert.True(filter.IsClean("yorum"));
    }
}
