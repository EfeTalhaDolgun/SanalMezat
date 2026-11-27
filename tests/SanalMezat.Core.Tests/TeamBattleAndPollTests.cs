using SanalMezat.Core.Auctions;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;
using SanalMezat.Core.Live;
using SanalMezat.Core.Storage;

namespace SanalMezat.Core.Tests;

public class TeamBattleAndPollTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 9, 0, 0, TimeSpan.Zero);

    private static readonly AuctionRules Rules = new(100, 50, TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3));

    private readonly InMemoryGameStore _store = new();
    private readonly GoldLedger _ledger;
    private readonly GameSession _session;
    private int _eventId;

    public TeamBattleAndPollTests()
    {
        _ledger = new GoldLedger(10_000, _store);
        _session = new GameSession(new AuctionHouse(_ledger), Rules, economy: new EconomyOptions(DailyBonus: 0));
    }

    private static AuctionItem Item(int id, Rarity rarity = Rarity.Common) =>
        new($"item-{id}", $"Eşya {id}", rarity, "Hikâye.", "gem", 100, TimeSpan.FromSeconds(60));

    private IReadOnlyList<GameNotification> Say(string user, string text, double atSeconds) =>
        _session.Handle(new ChatMessageEvent($"e{_eventId++}", user, user, text), T0.AddSeconds(atSeconds));

    /// <summary>Balance without progression rewards (quests/achievements are tested elsewhere).</summary>
    private long BalanceExcludingProgression(string user, IEnumerable<GameNotification> notes) =>
        _ledger.GetBalance(user) - notes.Sum(n => n switch
        {
            QuestCompleted q when q.UserId == user => q.Reward,
            AchievementUnlocked a when a.UserId == user => a.Reward,
            _ => 0,
        });

    // ---- Team battle -------------------------------------------------------------

    [Fact]
    public void Joining_a_team_only_works_during_a_team_round()
    {
        _session.StartAuction(Item(1), T0);
        Assert.Empty(Say("ali", "!kirmizi", 1));

        _session.StartAuction(Item(2), T0.AddSeconds(2), AuctionMode.Team);
        var joined = Assert.IsType<TeamJoined>(Assert.Single(Say("ali", "!KIRMIZI", 3)));
        Assert.Equal(Team.Red, joined.Team);
    }

    [Fact]
    public void Team_choice_cannot_be_switched_within_a_round()
    {
        _session.StartAuction(Item(1), T0, AuctionMode.Team);
        Say("ali", "!mavi", 1);

        Assert.Empty(Say("ali", "!kirmizi", 2));
    }

    [Fact]
    public void Winning_team_bidders_get_a_free_bonus_and_losers_lose_nothing()
    {
        var notes = new List<GameNotification>();
        notes.AddRange(_session.StartAuction(Item(1), T0, AuctionMode.Team));
        notes.AddRange(Say("ali", "!kirmizi", 1));
        notes.AddRange(Say("ayse", "!kirmizi", 1));
        notes.AddRange(Say("mert", "!mavi", 1));
        notes.AddRange(Say("deniz", "!kirmizi", 1)); // joins but never bids
        notes.AddRange(Say("mert", "!100", 2));
        notes.AddRange(Say("ayse", "!150", 3));
        notes.AddRange(Say("mert", "!200", 6));
        notes.AddRange(Say("ali", "!250", 7));       // red wins
        Assert.Equal((3, 1), _session.TeamSizes);
        notes.AddRange(_session.Tick(T0.AddSeconds(120)));

        var ended = Assert.Single(notes.OfType<TeamBattleEnded>());
        Assert.Equal((Team.Red, 50L, 2), (ended.WinningTeam, ended.BonusPerPlayer, ended.RewardedPlayers));

        Assert.Equal(10_000 - 250 + 50, BalanceExcludingProgression("ali", notes));
        Assert.Equal(10_000 + 50, BalanceExcludingProgression("ayse", notes));
        Assert.Equal(10_000, BalanceExcludingProgression("mert", notes));
        Assert.Equal(10_000, _ledger.GetBalance("deniz"));
    }

    [Fact]
    public void No_team_wins_when_the_winner_has_no_team()
    {
        _session.StartAuction(Item(1), T0, AuctionMode.Team);
        Say("ali", "!kirmizi", 1);
        Say("ali", "!100", 2);
        Say("solo", "!150", 3);

        var ended = Assert.Single(_session.Tick(T0.AddSeconds(120)).OfType<TeamBattleEnded>());

        Assert.Null(ended.WinningTeam);
        Assert.Equal(0, ended.RewardedPlayers);
    }

    [Fact]
    public void Deleted_player_gets_no_team_bonus_and_is_not_recreated()
    {
        _session.StartAuction(Item(1), T0, AuctionMode.Team);
        Say("ali", "!kirmizi", 1);
        Say("ayse", "!kirmizi", 1);
        Say("ayse", "!100", 2);
        Say("ali", "!150", 3);   // ali leads, ayse is a red bidder
        Assert.IsType<PlayerDataDeleted>(Assert.Single(_session.DeletePlayerData("ayse")));

        var ended = Assert.Single(_session.Tick(T0.AddSeconds(120)).OfType<TeamBattleEnded>());

        Assert.Equal(1, ended.RewardedPlayers);
        Assert.False(_store.PlayerExists("ayse"));
    }

    [Fact]
    public void Teams_reset_for_the_next_round()
    {
        _session.StartAuction(Item(1), T0, AuctionMode.Team);
        Say("ali", "!mavi", 1);
        _session.Tick(T0.AddSeconds(120));

        _session.StartAuction(Item(2), T0.AddSeconds(130), AuctionMode.Team);
        var joined = Assert.IsType<TeamJoined>(Assert.Single(Say("ali", "!kirmizi", 131)));
        Assert.Equal(Team.Red, joined.Team);
    }

    // ---- Poll -----------------------------------------------------------------------

    [Fact]
    public void Poll_announces_its_options()
    {
        var opened = Assert.IsType<PollOpened>(Assert.Single(
            _session.OpenPoll([Item(1), Item(2), Item(3)], T0, TimeSpan.FromSeconds(20))));

        Assert.Equal(3, opened.Options.Count);
        Assert.Equal(T0.AddSeconds(20), opened.EndsAt);
    }

    [Fact]
    public void Most_voted_option_wins_with_one_changeable_vote_per_viewer()
    {
        _session.OpenPoll([Item(1), Item(2), Item(3)], T0, TimeSpan.FromSeconds(20));
        Say("ali", "!oy 1", 1);
        Say("ali", "!oy 3", 2);  // changed vote
        Say("ayse", "!oy 3", 3);
        Say("mert", "!oy 2", 4);
        Say("mert", "!oy 9", 5); // invalid, ignored (keeps vote 2)

        Assert.Empty(_session.Tick(T0.AddSeconds(19)));
        var closed = Assert.IsType<PollClosed>(Assert.Single(_session.Tick(T0.AddSeconds(20))));

        Assert.Equal(Item(3), closed.Winner);
        Assert.Equal([0, 1, 2], closed.Votes);
        Assert.Empty(_session.Tick(T0.AddSeconds(21)));
    }

    [Fact]
    public void Tie_goes_to_the_earlier_option_and_no_votes_picks_the_first()
    {
        _session.OpenPoll([Item(1), Item(2)], T0, TimeSpan.FromSeconds(20));
        Say("ali", "!oy 2", 1);
        Say("ayse", "!oy 1", 2);
        var tie = Assert.IsType<PollClosed>(Assert.Single(_session.Tick(T0.AddSeconds(20))));
        Assert.Equal(Item(1), tie.Winner);

        _session.OpenPoll([Item(5), Item(6)], T0.AddSeconds(30), TimeSpan.FromSeconds(20));
        var empty = Assert.IsType<PollClosed>(Assert.Single(_session.Tick(T0.AddSeconds(50))));
        Assert.Equal(Item(5), empty.Winner);
    }

    [Fact]
    public void Votes_are_free_and_not_bids()
    {
        _session.StartAuction(Item(9), T0);
        _session.OpenPoll([Item(1), Item(2)], T0, TimeSpan.FromSeconds(20));

        Assert.Empty(Say("ali", "!oy 2", 1));
        Assert.Null(_session.Auctions.Current?.HighestBid);
        Assert.Null(_store.GetBalance("ali"));
    }

    [Fact]
    public void Paused_game_freezes_the_poll()
    {
        _session.OpenPoll([Item(1), Item(2)], T0, TimeSpan.FromSeconds(20));
        _session.Pause(T0.AddSeconds(5));
        Assert.Empty(_session.Tick(T0.AddSeconds(100)));

        _session.Resume(T0.AddSeconds(100));

        Assert.Empty(_session.Tick(T0.AddSeconds(114)));
        Assert.Single(_session.Tick(T0.AddSeconds(115)));
    }

    [Fact]
    public void Only_one_poll_at_a_time()
    {
        _session.OpenPoll([Item(1), Item(2)], T0, TimeSpan.FromSeconds(20));
        Assert.Empty(_session.OpenPoll([Item(3), Item(4)], T0.AddSeconds(1), TimeSpan.FromSeconds(20)));
        Assert.True(_session.IsPollOpen);
    }

    [Fact]
    public void Every_poll_option_is_shown_on_stream_so_its_name_is_never_reused()
    {
        _session.OpenPoll([Item(1), Item(2), Item(3)], T0, TimeSpan.FromSeconds(20));

        Assert.Equal(["Eşya 1", "Eşya 2", "Eşya 3"], _store.GetUsedItemNames().Order());
    }
}
