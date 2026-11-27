using SanalMezat.Core.Auctions;

namespace SanalMezat.Core.Tests;

public class AuctionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 20, 0, 0, TimeSpan.Zero);

    private static readonly AuctionRules Rules = new(
        StartingPrice: 100,
        MinIncrement: 50,
        Duration: TimeSpan.FromSeconds(60),
        AntiSnipeWindow: TimeSpan.FromSeconds(5),
        AntiSnipeExtension: TimeSpan.FromSeconds(10),
        BidCooldown: TimeSpan.FromSeconds(3));

    private static Auction NewAuction() => new("item-1", Rules, T0);

    [Fact]
    public void First_bid_below_starting_price_is_rejected()
    {
        var result = NewAuction().PlaceBid("ali", 99, availableGold: 1000, T0.AddSeconds(1));
        Assert.Equal(BidRejection.BelowMinimum, result);
    }

    [Fact]
    public void First_bid_at_starting_price_becomes_highest()
    {
        var auction = NewAuction();
        var result = auction.PlaceBid("ali", 100, 1000, T0.AddSeconds(1));

        Assert.Equal(BidRejection.None, result);
        Assert.Equal(new Bid("ali", 100), auction.HighestBid);
    }

    [Fact]
    public void Next_bid_must_beat_highest_by_min_increment()
    {
        var auction = NewAuction();
        auction.PlaceBid("ali", 100, 1000, T0.AddSeconds(1));

        Assert.Equal(BidRejection.BelowMinimum, auction.PlaceBid("ayse", 149, 1000, T0.AddSeconds(2)));
        Assert.Equal(BidRejection.None, auction.PlaceBid("ayse", 150, 1000, T0.AddSeconds(2)));
        Assert.Equal(200, auction.MinimumNextBid);
    }

    [Fact]
    public void Bid_above_available_gold_is_rejected()
    {
        var result = NewAuction().PlaceBid("ali", 500, availableGold: 499, T0.AddSeconds(1));
        Assert.Equal(BidRejection.InsufficientGold, result);
    }

    [Fact]
    public void Current_leader_cannot_outbid_themselves()
    {
        var auction = NewAuction();
        auction.PlaceBid("ali", 100, 1000, T0.AddSeconds(1));

        Assert.Equal(BidRejection.AlreadyLeading, auction.PlaceBid("ali", 300, 1000, T0.AddSeconds(10)));
    }

    [Fact]
    public void User_must_wait_cooldown_between_bids()
    {
        var auction = NewAuction();
        auction.PlaceBid("ali", 100, 1000, T0.AddSeconds(1));
        auction.PlaceBid("ayse", 150, 1000, T0.AddSeconds(2));

        Assert.Equal(BidRejection.Cooldown, auction.PlaceBid("ali", 200, 1000, T0.AddSeconds(3)));
        Assert.Equal(BidRejection.None, auction.PlaceBid("ali", 200, 1000, T0.AddSeconds(4)));
    }

    [Fact]
    public void Bid_in_last_seconds_extends_end_time()
    {
        var auction = NewAuction();
        auction.PlaceBid("ali", 100, 1000, T0.AddSeconds(57));

        Assert.Equal(T0.AddSeconds(67), auction.EndsAt);
    }

    [Fact]
    public void Bid_before_anti_snipe_window_does_not_extend()
    {
        var auction = NewAuction();
        auction.PlaceBid("ali", 100, 1000, T0.AddSeconds(30));

        Assert.Equal(T0.AddSeconds(60), auction.EndsAt);
    }

    [Fact]
    public void Bid_after_end_is_rejected()
    {
        var auction = NewAuction();
        auction.Tick(T0.AddSeconds(60));

        Assert.Equal(BidRejection.NotRunning, auction.PlaceBid("ali", 100, 1000, T0.AddSeconds(61)));
    }

    [Fact]
    public void Tick_before_end_returns_no_outcome()
    {
        var auction = NewAuction();
        Assert.Null(auction.Tick(T0.AddSeconds(59)));
        Assert.Equal(AuctionStatus.Running, auction.Status);
    }

    [Fact]
    public void Tick_at_end_declares_highest_bidder_winner()
    {
        var auction = NewAuction();
        auction.PlaceBid("ali", 100, 1000, T0.AddSeconds(1));
        auction.PlaceBid("ayse", 150, 1000, T0.AddSeconds(2));

        var outcome = auction.Tick(T0.AddSeconds(60));

        Assert.NotNull(outcome);
        Assert.Equal(new Bid("ayse", 150), outcome.WinningBid);
        Assert.Equal(AuctionStatus.Finished, auction.Status);
    }

    [Fact]
    public void Ended_auction_without_bids_has_no_winner()
    {
        var outcome = NewAuction().Tick(T0.AddSeconds(60));

        Assert.NotNull(outcome);
        Assert.Null(outcome.WinningBid);
    }

    [Fact]
    public void Outcome_is_reported_only_once()
    {
        var auction = NewAuction();
        auction.Tick(T0.AddSeconds(60));

        Assert.Null(auction.Tick(T0.AddSeconds(61)));
    }

    [Fact]
    public void Cancelled_auction_rejects_bids_and_has_no_outcome()
    {
        var auction = NewAuction();
        auction.PlaceBid("ali", 100, 1000, T0.AddSeconds(1));
        auction.Cancel();

        Assert.Equal(AuctionStatus.Cancelled, auction.Status);
        Assert.Equal(BidRejection.NotRunning, auction.PlaceBid("ayse", 150, 1000, T0.AddSeconds(2)));
        Assert.Null(auction.Tick(T0.AddSeconds(60)));
    }
}
