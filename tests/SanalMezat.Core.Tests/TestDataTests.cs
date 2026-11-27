using SanalMezat.Core.Auctions;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;
using SanalMezat.Core.Live;
using SanalMezat.Core.Storage;

namespace SanalMezat.Core.Tests;

/// <summary>Test tools write "test:" players; the host can wipe them before going live.</summary>
public class TestDataTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 28, 20, 0, 0, TimeSpan.Zero);

    private static readonly AuctionRules Rules = new(100, 50, TimeSpan.FromSeconds(30),
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3));

    private readonly InMemoryGameStore _store = new();
    private readonly GoldLedger _ledger;
    private readonly GameSession _session;
    private int _eventId;

    public TestDataTests()
    {
        _ledger = new GoldLedger(1000, _store);
        _session = new GameSession(new AuctionHouse(_ledger), Rules, economy: new EconomyOptions(DailyBonus: 0));
    }

    private static AuctionItem Item(int id) =>
        new($"item-{id}", $"Eşya {id}", Rarity.Common, "Hikâye.", "gem", 100, TimeSpan.FromSeconds(30));

    private IReadOnlyList<GameNotification> Say(string userId, string text, double atSeconds) =>
        _session.Handle(new ChatMessageEvent($"e{_eventId++}", userId, userId.Replace("test:", ""), text),
            T0.AddSeconds(atSeconds));

    [Theory]
    [InlineData("test:sen", true)]
    [InlineData("test:kartal34", true)]
    [InlineData("sen", false)]
    [InlineData("TEST:sen", false)]
    [InlineData("123456", false)]
    public void Recognises_test_players(string userId, bool expected)
    {
        Assert.Equal(expected, TestPlayers.IsTest(userId));
    }

    [Fact]
    public void Deletes_every_test_player_and_keeps_real_viewers()
    {
        _session.StartAuction(Item(1), T0);
        Say("test:sen", "!100", 1);
        Say("real-1", "!150", 2);
        _session.Tick(T0.AddSeconds(30));
        _session.StartAuction(Item(2), T0.AddSeconds(40));
        Say("test:kartal34", "!100", 41);
        _session.Tick(T0.AddSeconds(70));

        var notes = _session.DeleteTestData();

        Assert.Equal([new TestDataDeleted(2)], notes);
        Assert.False(_store.PlayerExists("test:sen"));
        Assert.False(_store.PlayerExists("test:kartal34"));
        Assert.Single(_store.GetInventory("real-1"));
        Assert.Equal(["real-1"], _session.TopCollectors(5).Select(r => r.UserId));
    }

    [Fact]
    public void Deleted_test_players_get_no_later_bonus()
    {
        _session.StartAuction(Item(1), T0);
        Say("test:sen", "!100", 1);
        _session.Tick(T0.AddSeconds(30));
        _session.DeleteTestData();

        var bonus = _session.GrantBonus(100);

        Assert.Equal([new BonusGranted(100, 0)], bonus);
        Assert.False(_store.PlayerExists("test:sen"));
    }

    [Fact]
    public void Waits_while_a_test_player_leads_the_running_round()
    {
        _session.StartAuction(Item(1), T0);
        Say("test:sen", "!100", 1);

        Assert.Equal([new PlayerDeletionBlocked("sen")], _session.DeleteTestData());
        Assert.True(_store.PlayerExists("test:sen"));
    }

    [Fact]
    public void Nothing_to_delete_is_reported_as_zero()
    {
        Assert.Equal([new TestDataDeleted(0)], _session.DeleteTestData());
    }
}
