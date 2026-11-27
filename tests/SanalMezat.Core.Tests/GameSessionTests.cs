using SanalMezat.Core.Auctions;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;
using SanalMezat.Core.Live;

namespace SanalMezat.Core.Tests;

public class GameSessionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 20, 0, 0, TimeSpan.Zero);

    private static readonly AuctionRules Rules = new(100, 50, TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3));

    private static readonly AuctionItem Item = new("item-1", "Ejder Pulu", Rarity.Common,
        "Bir ejderin dökülen son pulu.", "scale", StartingPrice: 100, Duration: TimeSpan.FromSeconds(60));

    // These tests cover other behaviour; the daily bonus has its own tests.
    private static readonly EconomyOptions NoDailyBonus = new(DailyBonus: 0);

    private readonly GoldLedger _ledger = new(1000);
    private readonly GameSession _session;
    private int _nextId;

    public GameSessionTests()
    {
        _session = new GameSession(new AuctionHouse(_ledger), Rules, economy: NoDailyBonus);
    }

    private ChatMessageEvent Chat(string user, string text) =>
        new($"e{_nextId++}", user, user.ToUpperInvariant(), text);

    [Fact]
    public void Starting_an_auction_announces_item_and_price()
    {
        var notes = _session.StartAuction(Item, T0);

        var started = Assert.IsType<AuctionStarted>(Assert.Single(notes));
        Assert.Equal(Item, started.Item);
        Assert.Equal(T0.AddSeconds(60), started.EndsAt);
    }

    [Fact]
    public void Item_sets_starting_price_and_duration()
    {
        var legendary = Item with { Rarity = Rarity.Legendary, StartingPrice = 500, Duration = TimeSpan.FromSeconds(90) };

        var started = Assert.IsType<AuctionStarted>(Assert.Single(_session.StartAuction(legendary, T0)));

        Assert.Equal(T0.AddSeconds(90), started.EndsAt);
        Assert.Equal(500, _session.Auctions.Current?.MinimumNextBid);
    }

    [Fact]
    public void Bid_command_in_chat_is_accepted_with_display_name()
    {
        _session.StartAuction(Item, T0);

        var notes = _session.Handle(Chat("ali", "!200"), T0.AddSeconds(1));

        var accepted = Assert.IsType<BidAccepted>(Assert.Single(notes));
        Assert.Equal(("ali", "ALI", 200L), (accepted.UserId, accepted.DisplayName, accepted.Amount));
        Assert.False(accepted.Extended);
    }

    [Fact]
    public void Late_bid_reports_extension()
    {
        _session.StartAuction(Item, T0);

        var notes = _session.Handle(Chat("ali", "!200"), T0.AddSeconds(58));

        var accepted = Assert.IsType<BidAccepted>(Assert.Single(notes));
        Assert.True(accepted.Extended);
        Assert.Equal(T0.AddSeconds(68), accepted.EndsAt);
    }

    [Fact]
    public void Invalid_bid_is_reported_with_reason()
    {
        _session.StartAuction(Item, T0);

        var notes = _session.Handle(Chat("ali", "!5000"), T0.AddSeconds(1));

        var rejected = Assert.IsType<BidRejected>(Assert.Single(notes));
        Assert.Equal(BidRejection.InsufficientGold, rejected.Reason);
    }

    [Fact]
    public void Normal_chat_message_does_nothing()
    {
        _session.StartAuction(Item, T0);

        Assert.Empty(_session.Handle(Chat("ali", "selam"), T0.AddSeconds(1)));
        Assert.Equal(1000, _ledger.GetBalance("ali"));
    }

    [Fact]
    public void Gift_only_produces_thanks_and_never_affects_economy()
    {
        _session.StartAuction(Item, T0);
        _session.Handle(Chat("ayse", "!150"), T0.AddSeconds(1));

        var notes = _session.Handle(new GiftEvent("g1", "ali", "ALI", "Rose", 5), T0.AddSeconds(2));

        var gift = Assert.IsType<GiftReceived>(Assert.Single(notes));
        Assert.Equal(("ALI", "Rose", 5), (gift.DisplayName, gift.GiftName, gift.Count));
        Assert.Equal(1000, _ledger.GetBalance("ali"));
        Assert.Equal("ayse", _session.Auctions.Current?.HighestBid?.UserId);
    }

    [Fact]
    public void Duplicate_event_is_ignored()
    {
        _session.StartAuction(Item, T0);
        var bid = new ChatMessageEvent("same-id", "ali", "ALI", "!200");

        _session.Handle(bid, T0.AddSeconds(1));
        var second = _session.Handle(bid with { Text = "!300" }, T0.AddSeconds(10));

        Assert.Empty(second);
        Assert.Equal(200, _session.Auctions.Current?.HighestBid?.Amount);
    }

    [Fact]
    public void Tick_at_end_announces_winner_and_charges_them()
    {
        _session.StartAuction(Item, T0);
        _session.Handle(Chat("ali", "!300"), T0.AddSeconds(1));

        var notes = _session.Tick(T0.AddSeconds(60));

        var ended = Assert.IsType<AuctionEnded>(notes[0]);
        Assert.Equal(Item, ended.Item);
        Assert.Equal(new Winner("ali", "ALI", 300), ended.Winner);

        // First win also pays the daily win quest and the first-item achievement (free Altın).
        var rewards = notes.Skip(1).Sum(n => n switch
        {
            QuestCompleted q => q.Reward,
            AchievementUnlocked a => a.Reward,
            _ => 0,
        });
        Assert.Equal(1000 - 300 + rewards, _ledger.GetBalance("ali"));
        Assert.Equal(250, rewards);
    }

    [Fact]
    public void Tick_before_end_is_silent()
    {
        _session.StartAuction(Item, T0);
        Assert.Empty(_session.Tick(T0.AddSeconds(30)));
    }
}
