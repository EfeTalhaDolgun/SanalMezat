using SanalMezat.Core.Auctions;
using SanalMezat.Core.Economy;

namespace SanalMezat.Core.Tests;

public class AuctionHouseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 20, 0, 0, TimeSpan.Zero);

    private static readonly AuctionRules Rules = new(100, 50, TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3));

    [Fact]
    public void New_player_gets_starting_balance()
    {
        var ledger = new GoldLedger(startingBalance: 1000);
        Assert.Equal(1000, ledger.GetBalance("ali"));
    }

    [Fact]
    public void Debit_fails_when_balance_is_insufficient()
    {
        var ledger = new GoldLedger(100);

        Assert.False(ledger.TryDebit("ali", 101));
        Assert.Equal(100, ledger.GetBalance("ali"));
    }

    [Fact]
    public void Only_the_winner_pays()
    {
        var ledger = new GoldLedger(1000);
        var house = new AuctionHouse(ledger);
        house.Start("item-1", Rules, T0);
        house.PlaceBid("ali", 100, T0.AddSeconds(1));
        house.PlaceBid("ayse", 300, T0.AddSeconds(2));

        var outcome = house.Tick(T0.AddSeconds(60));

        Assert.Equal("ayse", outcome?.WinningBid?.UserId);
        Assert.Equal(700, ledger.GetBalance("ayse"));
        Assert.Equal(1000, ledger.GetBalance("ali"));
    }

    [Fact]
    public void Bid_is_limited_by_ledger_balance()
    {
        var house = new AuctionHouse(new GoldLedger(200));
        house.Start("item-1", Rules, T0);

        Assert.Equal(BidRejection.InsufficientGold, house.PlaceBid("ali", 201, T0.AddSeconds(1)));
    }

    [Fact]
    public void Bid_without_running_auction_is_rejected()
    {
        var house = new AuctionHouse(new GoldLedger(1000));
        Assert.Equal(BidRejection.NotRunning, house.PlaceBid("ali", 100, T0));
    }
}
