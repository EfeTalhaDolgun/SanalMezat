using SanalMezat.Core.Auctions;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;
using SanalMezat.Core.Live;
using SanalMezat.Core.Storage;

namespace SanalMezat.Core.Tests;

public class PersistentEconomyTests
{
    // 20:00 UTC = 23:00 in TÃ¼rkiye; one hour later it is the next Turkish day.
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 20, 0, 0, TimeSpan.Zero);

    private static readonly AuctionRules Rules = new(100, 50, TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3));

    private static readonly AuctionItem Item = new("item-1", "PaslÄ± KÄ±lÄ±Ã§", Rarity.Legendary,
        "HikÃ¢ye.", "sword", StartingPrice: 100, Duration: TimeSpan.FromSeconds(60));

    private readonly InMemoryGameStore _store = new();
    private readonly GoldLedger _ledger;
    private readonly GameSession _session;
    private int _nextId;

    public PersistentEconomyTests()
    {
        _ledger = new GoldLedger(1000, _store);
        _session = new GameSession(new AuctionHouse(_ledger), Rules, economy: new EconomyOptions(DailyBonus: 200));
    }

    private IReadOnlyList<GameNotification> Say(string user, string text, DateTimeOffset at) =>
        _session.Handle(new ChatMessageEvent($"e{_nextId++}", user, user.ToUpperInvariant(), text), at);

    [Fact]
    public void Ledger_balances_live_in_the_store()
    {
        Assert.True(_ledger.TryDebit("ali", 300));

        Assert.Equal(700, _store.GetBalance("ali"));
        Assert.Equal(700, new GoldLedger(1000, _store).GetBalance("ali"));
    }

    [Fact]
    public void Winner_gets_the_item_in_their_inventory()
    {
        _session.StartAuction(Item, T0);
        Say("ali", "!100", T0.AddSeconds(1));
        Say("ayse", "!150", T0.AddSeconds(2));

        _session.Tick(T0.AddSeconds(60));

        var owned = Assert.Single(_store.GetInventory("ayse"));
        Assert.Equal((Item, 150L), (owned.Item, owned.Price));
        Assert.Empty(_store.GetInventory("ali"));
    }

    [Fact]
    public void Started_item_names_are_marked_used()
    {
        _session.StartAuction(Item, T0);
        Assert.Contains("PaslÄ± KÄ±lÄ±Ã§", _store.GetUsedItemNames());
    }

    [Fact]
    public void Bidders_display_names_are_stored_for_the_leaderboard()
    {
        _session.StartAuction(Item, T0);
        Say("ali", "!100", T0.AddSeconds(1));
        _session.Tick(T0.AddSeconds(60));

        Assert.Equal([new CollectorRank("ali", "ALI", 1, 1)], _session.TopCollectors(5));
    }

    [Fact]
    public void Plain_chat_stores_nothing()
    {
        Say("mert", "selam", T0);

        Assert.Empty(_store.FindUserIdsByDisplayName("MERT"));
        Assert.Null(_store.GetBalance("mert"));
    }

    [Fact]
    public void First_accepted_bid_of_the_day_grants_daily_bonus_before_bidding()
    {
        _session.StartAuction(Item, T0);

        var notes = Say("ali", "!1200", T0.AddSeconds(1)); // only affordable with the bonus

        Assert.IsType<DailyBonusGranted>(notes[0]);
        Assert.IsType<BidAccepted>(notes[1]);
        Assert.Equal(1200, _ledger.GetBalance("ali")); // 1000 + 200, not charged until winning
    }

    [Fact]
    public void Daily_bonus_is_granted_once_per_turkish_day()
    {
        _session.StartAuction(Item, T0);
        Say("ali", "!100", T0.AddSeconds(1));
        Say("ayse", "!150", T0.AddSeconds(2));

        var sameDay = Say("ali", "!200", T0.AddSeconds(10));
        Assert.DoesNotContain(sameDay, n => n is DailyBonusGranted);

        _session.StartAuction(Item with { Id = "item-2", Name = "Yeni" }, T0.AddHours(1));
        var nextDay = Say("ali", "!100", T0.AddHours(1).AddSeconds(1));
        Assert.Contains(nextDay, n => n is DailyBonusGranted);
    }

    [Fact]
    public void Rejected_bid_does_not_grant_daily_bonus()
    {
        _session.StartAuction(Item, T0);

        var notes = Say("ali", "!1", T0.AddSeconds(1));

        Assert.DoesNotContain(notes, n => n is DailyBonusGranted);
        Assert.Equal(1000, _ledger.GetBalance("ali"));
    }

    [Fact]
    public void Rejected_bid_writes_nothing_to_the_store()
    {
        _session.StartAuction(Item, T0);

        Say("ali", "!1", T0.AddSeconds(1));

        Assert.Null(_store.GetBalance("ali"));
        Assert.Null(_store.GetLastDailyBonus("ali"));
    }

    [Fact]
    public void Same_display_name_for_two_players_blocks_deletion_and_lists_ids()
    {
        _session.StartAuction(Item, T0);
        _session.Handle(new ChatMessageEvent("x1", "u-1", "kartal", "!100"), T0.AddSeconds(1));
        _session.Handle(new ChatMessageEvent("x2", "u-2", "kartal", "!150"), T0.AddSeconds(2));
        _session.Tick(T0.AddSeconds(60));

        var ambiguous = Assert.IsType<PlayerNameAmbiguous>(Assert.Single(_session.DeletePlayerData("kartal")));

        Assert.Equal(["u-1", "u-2"], ambiguous.UserIds.Order());
        Assert.NotNull(_store.GetBalance("u-1"));
        Assert.NotNull(_store.GetBalance("u-2"));
    }

    [Fact]
    public void Host_can_delete_by_user_id()
    {
        _session.StartAuction(Item, T0);
        _session.Handle(new ChatMessageEvent("x1", "u-1", "kartal", "!100"), T0.AddSeconds(1));
        _session.Handle(new ChatMessageEvent("x2", "u-2", "kartal", "!150"), T0.AddSeconds(2));
        _session.Tick(T0.AddSeconds(60));

        Assert.IsType<PlayerDataDeleted>(Assert.Single(_session.DeletePlayerData("id:u-1")));

        Assert.Null(_store.GetBalance("u-1"));
        Assert.NotNull(_store.GetBalance("u-2"));
    }

    [Fact]
    public void Plain_input_is_always_a_display_name_never_an_id()
    {
        // "u-2" is player A's id AND player B's display name: plain input means the name.
        _session.StartAuction(Item, T0);
        _session.Handle(new ChatMessageEvent("x1", "u-2", "ayse", "!100"), T0.AddSeconds(1));
        _session.Handle(new ChatMessageEvent("x2", "u-9", "u-2", "!150"), T0.AddSeconds(2));
        _session.Tick(T0.AddSeconds(60));

        Assert.IsType<PlayerDataDeleted>(Assert.Single(_session.DeletePlayerData("u-2")));

        Assert.NotNull(_store.GetBalance("u-2")); // ayse (id u-2) untouched
        Assert.Null(_store.GetBalance("u-9"));    // the player named "u-2" was deleted
    }

    [Fact]
    public void Unknown_id_reports_not_found()
    {
        Assert.IsType<PlayerNotFound>(Assert.Single(_session.DeletePlayerData("id:yok")));
    }

    [Fact]
    public void Balance_command_shows_balance()
    {
        var shown = Assert.IsType<BalanceShown>(Assert.Single(Say("ali", "!bakiye", T0)));
        Assert.Equal(("ALI", 1000L), (shown.DisplayName, shown.Balance));
    }

    [Fact]
    public void Inventory_command_summarises_collection()
    {
        _session.StartAuction(Item, T0);
        Say("ali", "!100", T0.AddSeconds(1));
        _session.Tick(T0.AddSeconds(60));

        var shown = Assert.IsType<InventoryShown>(Assert.Single(Say("ali", "!ENVANTER", T0.AddSeconds(70))));

        Assert.Equal(("ALI", 1, 1), (shown.DisplayName, shown.ItemCount, shown.LegendaryCount));
        Assert.Equal(["PaslÄ± KÄ±lÄ±Ã§"], shown.RecentItems);
    }

    [Fact]
    public void Host_can_delete_a_players_data_by_display_name()
    {
        _session.StartAuction(Item, T0);
        Say("ali", "!100", T0.AddSeconds(1));
        _session.Tick(T0.AddSeconds(60));

        var deleted = Assert.IsType<PlayerDataDeleted>(Assert.Single(_session.DeletePlayerData("ALI")));

        Assert.Equal("ALI", deleted.DisplayName);
        Assert.Empty(_store.GetInventory("ali"));
        Assert.Null(_store.GetBalance("ali"));
        Assert.Empty(_session.TopCollectors(5));
    }

    [Fact]
    public void Deleting_the_current_leader_is_blocked_until_the_round_ends()
    {
        _session.StartAuction(Item, T0);
        Say("ali", "!100", T0.AddSeconds(1));

        Assert.IsType<PlayerDeletionBlocked>(Assert.Single(_session.DeletePlayerData("ALI")));
        Assert.NotEmpty(_store.FindUserIdsByDisplayName("ALI"));
    }

    [Fact]
    public void Deleting_an_unknown_player_reports_not_found()
    {
        Assert.IsType<PlayerNotFound>(Assert.Single(_session.DeletePlayerData("kimse")));
    }
}
