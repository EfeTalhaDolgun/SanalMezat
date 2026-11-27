using SanalMezat.Core.Auctions;

namespace SanalMezat.Core.Tests;

public class AuctionPauseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 20, 0, 0, TimeSpan.Zero);

    private static readonly AuctionRules Rules = new(100, 50, TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3));

    [Fact]
    public void Paused_auction_does_not_end()
    {
        var auction = new Auction("i", Rules, T0);
        auction.Pause(T0.AddSeconds(10));

        Assert.Null(auction.Tick(T0.AddSeconds(500)));
        Assert.True(auction.IsPaused);
    }

    [Fact]
    public void Resume_adds_paused_time_to_end()
    {
        var auction = new Auction("i", Rules, T0);
        auction.Pause(T0.AddSeconds(10));
        auction.Resume(T0.AddSeconds(100));

        Assert.False(auction.IsPaused);
        Assert.Equal(T0.AddSeconds(150), auction.EndsAt);
    }

    [Fact]
    public void Bids_are_rejected_while_paused()
    {
        var auction = new Auction("i", Rules, T0);
        auction.Pause(T0.AddSeconds(10));

        Assert.Equal(BidRejection.Paused, auction.PlaceBid("ali", 100, 1000, T0.AddSeconds(11)));
    }

    [Fact]
    public void Pause_and_resume_are_idempotent()
    {
        var auction = new Auction("i", Rules, T0);
        auction.Pause(T0.AddSeconds(10));
        auction.Pause(T0.AddSeconds(20));
        auction.Resume(T0.AddSeconds(30));
        auction.Resume(T0.AddSeconds(40));

        Assert.Equal(T0.AddSeconds(80), auction.EndsAt);
    }
}
