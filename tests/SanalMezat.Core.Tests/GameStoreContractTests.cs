using SanalMezat.Core.Items;
using SanalMezat.Core.Storage;
using SanalMezat.Persistence;

namespace SanalMezat.Core.Tests;

/// <summary>Every IGameStore implementation must pass these.</summary>
public abstract class GameStoreContractTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 20, 0, 0, TimeSpan.Zero);

    protected abstract IGameStore Store { get; }

    public virtual void Dispose() { }

    protected static OwnedItem Owned(string user, string name, Rarity rarity = Rarity.Common, long price = 100) =>
        new(user, new AuctionItem(Guid.NewGuid().ToString("N"), name, rarity, "Hikâye.", "sword", 100, TimeSpan.FromSeconds(30)),
            price, T0);

    [Fact]
    public void Unknown_player_has_no_balance()
    {
        Assert.Null(Store.GetBalance("ali"));
    }

    [Fact]
    public void Balance_round_trips()
    {
        Store.SetBalance("ali", 750);
        Assert.Equal(750, Store.GetBalance("ali"));
    }

    [Fact]
    public void Setting_display_name_does_not_invent_a_balance()
    {
        Store.SetDisplayName("ali", "Ali");
        Assert.Null(Store.GetBalance("ali"));
    }

    [Fact]
    public void Daily_bonus_date_round_trips()
    {
        Assert.Null(Store.GetLastDailyBonus("ali"));
        Store.SetLastDailyBonus("ali", new DateOnly(2026, 11, 27));
        Assert.Equal(new DateOnly(2026, 11, 27), Store.GetLastDailyBonus("ali"));
    }

    [Fact]
    public void Inventory_keeps_full_item_details_in_order()
    {
        Store.SetBalance("ali", 900);
        var first = Owned("ali", "Paslı Kılıç");
        var second = Owned("ali", "Kadim Taç «Buz Tacı»", Rarity.Legendary, price: 650);
        Store.AddOwnedItem(first);
        Store.AddOwnedItem(second);

        Assert.Equal([first, second], Store.GetInventory("ali"));
        Assert.Empty(Store.GetInventory("ayse"));
    }

    [Fact]
    public void Top_collectors_rank_by_count_then_legendaries()
    {
        foreach (var (user, name) in new[] { ("ali", "Ali"), ("ayse", "Ayşe"), ("mert", "Mert") })
        {
            Store.SetBalance(user, 0);
            Store.SetDisplayName(user, name);
        }
        Store.AddOwnedItem(Owned("ali", "A1"));
        Store.AddOwnedItem(Owned("ali", "A2"));
        Store.AddOwnedItem(Owned("ayse", "B1", Rarity.Legendary));
        Store.AddOwnedItem(Owned("ayse", "B2"));
        Store.AddOwnedItem(Owned("mert", "C1"));

        var top = Store.GetTopCollectors(2);

        Assert.Equal(
            [new CollectorRank("ayse", "Ayşe", 2, 1), new CollectorRank("ali", "Ali", 2, 0)],
            top);
    }

    [Fact]
    public void Used_item_names_are_remembered_case_insensitively()
    {
        Store.MarkItemNameUsed("Paslı Kılıç");
        Store.MarkItemNameUsed("Paslı Kılıç"); // idempotent

        Assert.Equal(["Paslı Kılıç"], Store.GetUsedItemNames());
    }

    [Fact]
    public void Players_can_be_found_by_display_name_including_duplicates()
    {
        Store.SetDisplayName("u-1", "kartal34");
        Store.SetDisplayName("u-2", "KARTAL34");
        Store.SetDisplayName("u-3", "baska");

        Assert.Equal(["u-1", "u-2"], Store.FindUserIdsByDisplayName("kartal34").Order());
        Assert.Empty(Store.FindUserIdsByDisplayName("yok"));
    }

    [Fact]
    public void Player_existence_is_known_by_user_id()
    {
        Store.SetBalance("u-1", 10);

        Assert.True(Store.PlayerExists("u-1"));
        Assert.False(Store.PlayerExists("u-2"));
    }

    [Fact]
    public void Deleting_a_player_removes_all_their_data()
    {
        Store.SetBalance("ali", 500);
        Store.SetDisplayName("ali", "Ali");
        Store.SetLastDailyBonus("ali", new DateOnly(2026, 11, 27));
        Store.AddOwnedItem(Owned("ali", "Paslı Kılıç"));

        Assert.True(Store.DeletePlayer("ali"));

        Assert.Null(Store.GetBalance("ali"));
        Assert.Null(Store.GetLastDailyBonus("ali"));
        Assert.Empty(Store.GetInventory("ali"));
        Assert.Empty(Store.FindUserIdsByDisplayName("Ali"));
        Assert.False(Store.DeletePlayer("ali"));
    }

    [Fact]
    public void Progress_keys_are_unique_per_scope_and_counted()
    {
        Assert.True(Store.AddProgressKey("ali", "q:2026-11-27:join", "item-1"));
        Assert.False(Store.AddProgressKey("ali", "q:2026-11-27:join", "item-1"));
        Assert.True(Store.AddProgressKey("ali", "q:2026-11-27:join", "item-2"));
        Assert.True(Store.AddProgressKey("ali", "q:2026-11-28:join", "item-1"));

        Assert.Equal(2, Store.CountProgressKeys("ali", "q:2026-11-27:join"));
        Assert.True(Store.HasProgressKey("ali", "q:2026-11-28:join", "item-1"));
        Assert.Equal(0, Store.CountProgressKeys("ayse", "q:2026-11-27:join"));
    }

    [Fact]
    public void Deleting_a_player_removes_progress()
    {
        Store.AddProgressKey("ali", "ach", "first-item");

        Store.DeletePlayer("ali");

        Assert.False(Store.HasProgressKey("ali", "ach", "first-item"));
    }

    [Fact]
    public void Transaction_commits_all_changes()
    {
        Store.InTransaction(() =>
        {
            Store.SetBalance("ali", 400);
            Store.AddOwnedItem(Owned("ali", "Paslı Kılıç"));
        });

        Assert.Equal(400, Store.GetBalance("ali"));
        Assert.Single(Store.GetInventory("ali"));
    }

    [Fact]
    public void Finds_user_ids_by_exact_case_sensitive_prefix()
    {
        Store.SetBalance("test:ali", 1);
        Store.SetDisplayName("test:ayse", "ayse");
        Store.SetBalance("ali", 1);
        Store.SetBalance("TEST:veli", 1);
        Store.SetBalance("test_x", 1);
        Store.SetBalance("test%", 1);

        Assert.Equal(["test:ali", "test:ayse"], Store.FindUserIdsWithPrefix("test:").Order());
        Assert.Empty(Store.FindUserIdsWithPrefix("yok:"));
    }
}

public sealed class InMemoryGameStoreTests : GameStoreContractTests
{
    protected override IGameStore Store { get; } = new InMemoryGameStore();
}

public sealed class SqliteGameStoreTests : GameStoreContractTests
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"sanalmezat-test-{Guid.NewGuid():N}.db");
    private SqliteGameStore _store;

    public SqliteGameStoreTests() => _store = new SqliteGameStore(_path);

    protected override IGameStore Store => _store;

    public override void Dispose()
    {
        _store.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public void Data_survives_reopening_the_database()
    {
        _store.SetBalance("ali", 321);
        _store.AddOwnedItem(Owned("ali", "Paslı Kılıç"));
        _store.MarkItemNameUsed("Paslı Kılıç");
        _store.Dispose();

        _store = new SqliteGameStore(_path);

        Assert.Equal(321, _store.GetBalance("ali"));
        Assert.Single(_store.GetInventory("ali"));
        Assert.Contains("Paslı Kılıç", _store.GetUsedItemNames());
    }

    [Fact]
    public void Failed_transaction_rolls_back_everything()
    {
        _store.SetBalance("ali", 1000);

        Assert.Throws<InvalidOperationException>(() => _store.InTransaction(() =>
        {
            _store.SetBalance("ali", 400);
            throw new InvalidOperationException("boom");
        }));

        Assert.Equal(1000, _store.GetBalance("ali"));
    }

    [Fact]
    public void Upgrading_removes_players_left_by_the_old_test_tools()
    {
        // Before test players had the "test:" prefix, the local tester was "sen" and the
        // simulated crowd used its display names as user ids.
        _store.SetBalance("sen", 900);
        _store.AddOwnedItem(Owned("sen", "Eski Test Eşyası"));
        _store.AddProgressKey("kartal34", "ach", "first-item");
        _store.SetBalance("kartal34", 1200);
        _store.SetBalance("12345678", 700); // a real viewer id stays
        _store.MarkItemNameUsed("Eski Test Eşyası");
        RewindSchemaVersion(2);

        _store = new SqliteGameStore(_path);

        Assert.False(_store.PlayerExists("sen"));
        Assert.Empty(_store.GetInventory("sen"));
        Assert.False(_store.PlayerExists("kartal34"));
        Assert.False(_store.HasProgressKey("kartal34", "ach", "first-item"));
        Assert.Equal(700, _store.GetBalance("12345678"));
        Assert.Contains("Eski Test Eşyası", _store.GetUsedItemNames()); // names stay burned
    }

    private void RewindSchemaVersion(int version)
    {
        _store.Dispose();
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_path};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA user_version = {version}";
        command.ExecuteNonQuery();
    }
}
