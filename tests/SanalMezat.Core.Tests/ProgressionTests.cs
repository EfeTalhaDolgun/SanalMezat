using SanalMezat.Core.Auctions;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;
using SanalMezat.Core.Live;
using SanalMezat.Core.Storage;

namespace SanalMezat.Core.Tests;

public class ProgressionTests
{
    // 09:00 UTC = 12:00 in Türkiye, so a whole test day fits before midnight.
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 9, 0, 0, TimeSpan.Zero);

    private static readonly AuctionRules Rules = new(100, 50, TimeSpan.FromSeconds(60),
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3));

    private readonly InMemoryGameStore _store = new();
    private readonly GoldLedger _ledger;
    private readonly GameSession _session;
    private DateTimeOffset _clock = T0;
    private int _eventId;
    private int _itemId;

    public ProgressionTests()
    {
        _ledger = new GoldLedger(100_000, _store);
        _session = new GameSession(new AuctionHouse(_ledger), Rules, economy: new EconomyOptions(DailyBonus: 0));
    }

    private static AuctionItem NewItem(int id, Rarity rarity = Rarity.Common) =>
        new($"item-{id}", $"Eşya {id}", rarity, "Hikâye.", "gem", 100, TimeSpan.FromSeconds(60));

    /// <summary>Runs a full round where <paramref name="bidders"/> bid in order; the last one wins.</summary>
    private List<GameNotification> PlayRound(Rarity rarity, params string[] bidders)
    {
        var notes = new List<GameNotification>();
        notes.AddRange(_session.StartAuction(NewItem(_itemId++, rarity), _clock));
        var amount = 100L;
        foreach (var user in bidders)
        {
            _clock = _clock.AddSeconds(4);
            notes.AddRange(_session.Handle(new ChatMessageEvent($"e{_eventId++}", user, user, $"!{amount}"), _clock));
            amount += 50;
        }
        _clock = _clock.AddSeconds(120);
        notes.AddRange(_session.Tick(_clock));
        return notes;
    }

    [Fact]
    public void Joining_three_different_auctions_completes_daily_quest_once()
    {
        var first = PlayRound(Rarity.Common, "ali", "ayse");
        var second = PlayRound(Rarity.Common, "ali", "ayse");
        var third = PlayRound(Rarity.Common, "ali", "ayse");
        var fourth = PlayRound(Rarity.Common, "ali", "ayse");

        Assert.DoesNotContain(first.Concat(second).OfType<QuestCompleted>(), q => q.UserId == "ali");
        var quest = Assert.Single(third.OfType<QuestCompleted>(), q => q.UserId == "ali");
        Assert.Equal(100, quest.Reward);
        Assert.DoesNotContain(fourth.OfType<QuestCompleted>(), q => q.UserId == "ali");
        Assert.Equal(100_100, _ledger.GetBalance("ali")); // never won, so only the quest reward
    }

    [Fact]
    public void Several_bids_in_one_auction_count_once()
    {
        PlayRound(Rarity.Common, "ali", "ayse", "ali", "ayse", "ali", "ayse");
        PlayRound(Rarity.Common, "ali", "ayse");

        Assert.DoesNotContain(_store.GetInventory("ali"), _ => true);
        Assert.Equal(100_000, _ledger.GetBalance("ali")); // 2 distinct auctions: no quest yet
    }

    [Fact]
    public void First_win_completes_win_quest_and_first_item_achievement()
    {
        var notes = PlayRound(Rarity.Common, "ali");

        Assert.Contains(notes, n => n is QuestCompleted { UserId: "ali", Reward: 150 });
        Assert.Contains(notes, n => n is AchievementUnlocked { UserId: "ali", Title: "İlk Eşya", Reward: 100 });
        Assert.Equal(100_000 - 100 + 150 + 100, _ledger.GetBalance("ali"));
    }

    [Fact]
    public void Win_quest_is_once_per_day_and_resets_next_day()
    {
        PlayRound(Rarity.Common, "ali");
        var sameDay = PlayRound(Rarity.Common, "ali");
        _clock = _clock.AddDays(1);
        var nextDay = PlayRound(Rarity.Common, "ali");

        Assert.DoesNotContain(sameDay, n => n is QuestCompleted { Reward: 150 });
        Assert.Contains(nextDay, n => n is QuestCompleted { Reward: 150 });
    }

    [Fact]
    public void Achievements_unlock_once_as_the_collection_grows()
    {
        var all = new List<GameNotification>();
        for (var i = 0; i < 5; i++)
            all.AddRange(PlayRound(Rarity.Common, "ali"));

        var titles = all.OfType<AchievementUnlocked>().Select(a => a.Title).ToList();
        Assert.Equal(["İlk Eşya", "Koleksiyoncu"], titles);
    }

    [Fact]
    public void Legendary_and_rainbow_achievements()
    {
        var all = new List<GameNotification>();
        foreach (var rarity in Enum.GetValues<Rarity>())
            all.AddRange(PlayRound(rarity, "ali"));

        var titles = all.OfType<AchievementUnlocked>().Select(a => a.Title).ToList();
        Assert.Contains("Efsane Avcısı", titles);
        Assert.Contains("Gökkuşağı Koleksiyonu", titles);
    }

    [Fact]
    public void Rejected_bids_make_no_quest_progress()
    {
        for (var i = 0; i < 3; i++)
        {
            _session.StartAuction(NewItem(_itemId++), _clock);
            _session.Handle(new ChatMessageEvent($"e{_eventId++}", "ali", "ali", "!1"), _clock.AddSeconds(1));
            _clock = _clock.AddSeconds(120);
            _session.Tick(_clock);
        }

        Assert.Equal(100_000, _ledger.GetBalance("ali"));
        Assert.Null(_store.GetBalance("ali"));
    }

    [Fact]
    public void Quest_command_shows_todays_progress()
    {
        PlayRound(Rarity.Common, "ayse", "ali");

        var shown = Assert.IsType<QuestStatusShown>(Assert.Single(
            _session.Handle(new ChatMessageEvent("q", "ali", "ali", "!görevler"), _clock)));

        Assert.Equal(
            [new QuestStatus("3 farklı mezata teklif ver", 1, 3, 100), new QuestStatus("Bir mezat kazan", 1, 1, 150)],
            shown.Quests);
    }
}
