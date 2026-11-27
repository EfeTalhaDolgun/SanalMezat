using SanalMezat.Core.Auctions;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;
using SanalMezat.Core.Live;
using SanalMezat.Core.Storage;
using SanalMezat.Persistence;

namespace SanalMezat.Core.Tests;

/// <summary>
/// If storing a round's result fails (disk full, locked file...), nothing of it is kept, the round
/// is void, and the game can go on with the next round instead of hanging.
/// </summary>
public sealed class SettlementFailureTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 28, 20, 0, 0, TimeSpan.Zero);

    private static readonly AuctionRules Rules = new(100, 50, TimeSpan.FromSeconds(30),
        TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(3));

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"sanalmezat-fail-{Guid.NewGuid():N}.db");
    private readonly SqliteGameStore _sqlite;
    private readonly FailingStore _store;
    private readonly GoldLedger _ledger;
    private readonly GameSession _session;
    private int _eventId;

    public SettlementFailureTests()
    {
        _sqlite = new SqliteGameStore(_path);
        _store = new FailingStore(_sqlite);
        _ledger = new GoldLedger(1000, _store);
        _session = new GameSession(new AuctionHouse(_ledger), Rules, economy: new EconomyOptions(DailyBonus: 0));
    }

    public void Dispose()
    {
        _sqlite.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    private static AuctionItem Item(int id) =>
        new($"item-{id}", $"Eşya {id}", Rarity.Common, "Hikâye.", "gem", 100, TimeSpan.FromSeconds(30));

    private void Say(string user, string text, double atSeconds) =>
        _session.Handle(new ChatMessageEvent($"e{_eventId++}", user, user, text), T0.AddSeconds(atSeconds));

    [Fact]
    public void Failed_settlement_voids_the_round_and_keeps_nothing()
    {
        _session.StartAuction(Item(1), T0);
        Say("ali", "!300", 1);
        _store.FailOnAddOwnedItem = true;

        var notes = _session.Tick(T0.AddSeconds(30));

        var voided = Assert.IsType<AuctionVoided>(Assert.Single(notes));
        Assert.Equal(Item(1), voided.Item);
        Assert.Contains("disk", voided.Reason);
        Assert.Equal(1000, _ledger.GetBalance("ali")); // the charge was rolled back
        Assert.Empty(_store.GetInventory("ali"));
        Assert.Empty(_session.Tick(T0.AddSeconds(31))); // reported once
    }

    [Fact]
    public void The_next_round_works_after_a_voided_one()
    {
        _session.StartAuction(Item(1), T0);
        Say("ali", "!300", 1);
        _store.FailOnAddOwnedItem = true;
        _session.Tick(T0.AddSeconds(30));
        _store.FailOnAddOwnedItem = false;

        _session.StartAuction(Item(2), T0.AddSeconds(40));
        Say("ali", "!200", 41);
        var notes = _session.Tick(T0.AddSeconds(70));

        Assert.Contains(notes, n => n is AuctionEnded { Winner.UserId: "ali" });
        Assert.Equal(800, _ledger.GetBalance("ali") - notes.Sum(n => n switch
        {
            QuestCompleted q => q.Reward,
            AchievementUnlocked a => a.Reward,
            _ => 0,
        }));
    }

    private sealed class FailingStore(IGameStore inner) : IGameStore
    {
        public bool FailOnAddOwnedItem { get; set; }

        public void AddOwnedItem(OwnedItem item)
        {
            if (FailOnAddOwnedItem)
                throw new IOException("disk dolu");
            inner.AddOwnedItem(item);
        }

        public long? GetBalance(string userId) => inner.GetBalance(userId);
        public void SetBalance(string userId, long balance) => inner.SetBalance(userId, balance);
        public void SetDisplayName(string userId, string displayName) => inner.SetDisplayName(userId, displayName);
        public IReadOnlyList<string> FindUserIdsByDisplayName(string displayName) => inner.FindUserIdsByDisplayName(displayName);
        public bool PlayerExists(string userId) => inner.PlayerExists(userId);
        public IReadOnlyList<string> FindUserIdsWithPrefix(string prefix) => inner.FindUserIdsWithPrefix(prefix);
        public DateOnly? GetLastDailyBonus(string userId) => inner.GetLastDailyBonus(userId);
        public void SetLastDailyBonus(string userId, DateOnly day) => inner.SetLastDailyBonus(userId, day);
        public IReadOnlyList<OwnedItem> GetInventory(string userId) => inner.GetInventory(userId);
        public IReadOnlyList<CollectorRank> GetTopCollectors(int count) => inner.GetTopCollectors(count);
        public IReadOnlyCollection<string> GetUsedItemNames() => inner.GetUsedItemNames();
        public void MarkItemNameUsed(string name) => inner.MarkItemNameUsed(name);
        public bool AddProgressKey(string userId, string scope, string key) => inner.AddProgressKey(userId, scope, key);
        public int CountProgressKeys(string userId, string scope) => inner.CountProgressKeys(userId, scope);
        public bool HasProgressKey(string userId, string scope, string key) => inner.HasProgressKey(userId, scope, key);
        public bool DeletePlayer(string userId) => inner.DeletePlayer(userId);
        public void InTransaction(Action action) => inner.InTransaction(action);
    }
}
