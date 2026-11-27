using SanalMezat.Core.Commands;

namespace SanalMezat.Core.Tests;

public class BidCommandParserTests
{
    [Theory]
    [InlineData("!500", 500)]
    [InlineData("  !750  ", 750)]
    [InlineData("!1", 1)]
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
    [InlineData("!-5")]
    [InlineData("!5 00")]
    [InlineData("!1.000")]
    [InlineData("merhaba !500")]
    [InlineData("!99999999999999999999999")]
    [InlineData("")]
    [InlineData(null)]
    public void Rejects_invalid_messages(string? message)
    {
        Assert.False(BidCommandParser.TryParse(message, out _));
    }
}
