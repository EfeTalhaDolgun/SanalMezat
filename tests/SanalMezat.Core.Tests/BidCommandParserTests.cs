using SanalMezat.Core.Commands;

namespace SanalMezat.Core.Tests;

public class BidCommandParserTests
{
    [Theory]
    [InlineData("!500", 500)]
    [InlineData("  !750  ", 750)]
    [InlineData("!1", 1)]
    // Thousands separators, as Turkish viewers often write them
    [InlineData("!1.000", 1000)]
    [InlineData("!1,000", 1000)]
    [InlineData("!12.500", 12500)]
    [InlineData("!1.000.000", 1000000)]
    // The currency name after the amount
    [InlineData("!1000 altın", 1000)]
    [InlineData("!1000 Altın", 1000)]
    [InlineData("!1000 ALTIN", 1000)]
    [InlineData("!1000 altin", 1000)]
    [InlineData("!1.500altın", 1500)]
    public void Parses_valid_bid_commands(string message, long expected)
    {
        Assert.True(BidCommandParser.TryParse(message, out var amount));
        Assert.Equal(expected, amount);
    }

    [Theory]
    [InlineData("500")]
    [InlineData("!")]
    [InlineData("!abc")]
    [InlineData("!0")]
    [InlineData("!0.000")]
    [InlineData("!-5")]
    [InlineData("!5 00")]
    [InlineData("! 500")]
    [InlineData("!1.5")]
    [InlineData("!1.50")]
    [InlineData("!1,0000")]
    [InlineData("!.500")]
    [InlineData("!1.")]
    [InlineData("!1..000")]
    [InlineData("!1.000,000")]
    [InlineData("!1000 tl")]
    [InlineData("!1000 altın altın")]
    [InlineData("!altın")]
    [InlineData("merhaba !500")]
    [InlineData("!99999999999999999999999")]
    [InlineData("!٥٠٠")] // non-ASCII digits
    [InlineData("")]
    [InlineData(null)]
    public void Rejects_invalid_messages(string? message)
    {
        Assert.False(BidCommandParser.TryParse(message, out _));
    }
}
