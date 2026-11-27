using SanalMezat.Core.Auctions;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;
using SanalMezat.Core.Live;
using SanalMezat.Core.Moderation;

namespace SanalMezat.Core.Tests;

public class HostControlsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 20, 0, 0, TimeSpan.Zero);

    private static readonly AuctionRules Rules = new(100, 50, TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3));

    private static readonly AuctionItem Item = new("item-1", "PaslÄ± KÄ±lÄ±Ã§", Rarity.Common,
        "HikÃ¢ye.", "sword", StartingPrice: 100, Duration: TimeSpan.FromSeconds(60));

    // These tests cover other behaviour; the daily bonus has its own tests.
    private static readonly EconomyOptions NoDailyBonus = new(DailyBonus: 0);

    private readonly GoldLedger _ledger = new(1000);
    private readonly GameSession _session;
    private int _nextId;

    public HostControlsTests()
    {
        _session = new GameSession(new AuctionHouse(_ledger), Rules, new ContentFilter(["kotu"]), NoDailyBonus);
    }

    private IReadOnlyList<GameNotification> Bid(string user, long amount, double atSeconds, string? displayName = null) =>
        _session.Handle(new ChatMessageEvent($"e{_nextId++}", user, displayName ?? user, $"!{amount}"), T0.AddSeconds(atSeconds));

    [Fact]
    public void Host_message_is_announced_as_host()
    {
        var note = Assert.IsType<HostAnnouncement>(Assert.Single(_session.HostMessage("HoÅŸ geldiniz!")));
        Assert.Equal("HoÅŸ geldiniz!", note.Text);
    }

    [Fact]
    public void Blank_host_message_is_ignored()
    {
        Assert.Empty(_session.HostMessage("   "));
    }

    [Fact]
    public void Pause_freezes_the_auction_and_resume_continues_it()
    {
        _session.StartAuction(Item, T0);

        Assert.IsType<GamePaused>(Assert.Single(_session.Pause(T0.AddSeconds(10))));
        Assert.Empty(_session.Tick(T0.AddSeconds(200)));

        var resumed = Assert.IsType<GameResumed>(Assert.Single(_session.Resume(T0.AddSeconds(200))));
        Assert.Equal(T0.AddSeconds(250), resumed.EndsAt);
    }

    [Fact]
    public void Cancelling_a_round_charges_nobody()
    {
        _session.StartAuction(Item, T0);
        Bid("ali", 300, 1);

        var cancelled = Assert.IsType<AuctionCancelled>(Assert.Single(_session.CancelAuction()));

        Assert.Equal(Item, cancelled.Item);
        Assert.Equal(1000, _ledger.GetBalance("ali"));
        Assert.Empty(_session.Tick(T0.AddSeconds(120)));
    }

    [Fact]
    public void Cancel_without_running_auction_does_nothing()
    {
        Assert.Empty(_session.CancelAuction());
    }

    [Fact]
    public void Bonus_goes_to_every_player_who_bid_this_session()
    {
        _session.StartAuction(Item, T0);
        Bid("ali", 100, 1);
        Bid("ayse", 150, 2);
        _session.Handle(new ChatMessageEvent("chat", "mert", "mert", "selam"), T0.AddSeconds(3));

        var bonus = Assert.IsType<BonusGranted>(Assert.Single(_session.GrantBonus(200)));

        Assert.Equal((200L, 2), (bonus.Amount, bonus.PlayerCount));
        Assert.Equal(1200, _ledger.GetBalance("ali"));
        Assert.Equal(1200, _ledger.GetBalance("ayse"));
        Assert.Equal(1000, _ledger.GetBalance("mert"));
    }

    [Fact]
    public void Rejected_bids_do_not_qualify_for_bonus()
    {
        _session.StartAuction(Item, T0);
        Bid("spammer", 1, 1);                     // below minimum
        Bid("rich", 99999, 2);                    // insufficient gold

        var bonus = Assert.IsType<BonusGranted>(Assert.Single(_session.GrantBonus(200)));

        Assert.Equal(0, bonus.PlayerCount);
        Assert.Equal(1000, _ledger.GetBalance("spammer"));
    }

    [Fact]
    public void Offensive_display_names_are_masked_in_notifications()
    {
        _session.StartAuction(Item, T0);

        var accepted = Assert.IsType<BidAccepted>(Assert.Single(Bid("u9", 100, 1, displayName: "kotu_adam")));

        Assert.StartsWith("izleyici-", accepted.DisplayName);
        Assert.Equal(accepted.DisplayName, _session.DisplayNameOf("u9"));
    }

    [Fact]
    public void Offensive_display_names_are_masked_for_gifts()
    {
        var gift = Assert.IsType<GiftReceived>(Assert.Single(
            _session.Handle(new GiftEvent("g", "u9", "kotu_adam", "Rose", 1), T0)));

        Assert.StartsWith("izleyici-", gift.DisplayName);
    }

    [Theory]
    [InlineData(AuctionMode.Normal, 100, 60)]
    [InlineData(AuctionMode.Flash, 100, 15)]
    [InlineData(AuctionMode.Boss, 200, 90)]
    [InlineData(AuctionMode.Surprise, 100, 60)]
    public void Auction_mode_shapes_price_and_duration(AuctionMode mode, long price, int seconds)
    {
        var started = Assert.IsType<AuctionStarted>(Assert.Single(_session.StartAuction(Item, T0, mode)));

        Assert.Equal(mode, started.Mode);
        Assert.Equal(T0.AddSeconds(seconds), started.EndsAt);
        Assert.Equal(price, _session.Auctions.Current?.MinimumNextBid);
    }
}
