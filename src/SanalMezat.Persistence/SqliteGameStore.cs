using System.Globalization;
using Microsoft.Data.Sqlite;
using SanalMezat.Core.Items;
using SanalMezat.Core.Storage;

namespace SanalMezat.Persistence;

/// <summary>
/// Local SQLite storage. One connection, used from the game thread only.
/// Schema changes are applied in order via PRAGMA user_version.
/// </summary>
public sealed class SqliteGameStore : IGameStore, IDisposable
{
    private const string DateFormat = "yyyy-MM-dd";

    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE players (
            user_id          TEXT PRIMARY KEY,
            display_name     TEXT,
            balance          INTEGER,
            last_daily_bonus TEXT
        );
        CREATE INDEX ix_players_display_name ON players(display_name COLLATE NOCASE);

        CREATE TABLE owned_items (
            id             INTEGER PRIMARY KEY AUTOINCREMENT,
            user_id        TEXT    NOT NULL REFERENCES players(user_id) ON DELETE CASCADE,
            item_id        TEXT    NOT NULL UNIQUE,
            name           TEXT    NOT NULL,
            rarity         INTEGER NOT NULL,
            story          TEXT    NOT NULL,
            icon_key       TEXT    NOT NULL,
            starting_price INTEGER NOT NULL,
            duration_ticks INTEGER NOT NULL,
            price          INTEGER NOT NULL,
            won_at         TEXT    NOT NULL
        );
        CREATE INDEX ix_owned_items_user ON owned_items(user_id);

        CREATE TABLE used_item_names (
            name TEXT PRIMARY KEY COLLATE NOCASE
        );
        """,
        """
        CREATE TABLE progress_keys (
            user_id TEXT NOT NULL,
            scope   TEXT NOT NULL,
            key     TEXT NOT NULL,
            PRIMARY KEY (user_id, scope, key)
        );
        """,
        // Before test players had the "test:" prefix, the local tester was "sen" and the simulated
        // crowd used its display names as user ids. No real viewer was ever stored, so drop them.
        """
        DELETE FROM owned_items   WHERE user_id IN (SELECT id FROM legacy_test_ids);
        DELETE FROM progress_keys WHERE user_id IN (SELECT id FROM legacy_test_ids);
        DELETE FROM players       WHERE user_id IN (SELECT id FROM legacy_test_ids);
        DROP TABLE legacy_test_ids;
        """,
    ];

    public bool AddProgressKey(string userId, string scope, string key) =>
        Execute("INSERT OR IGNORE INTO progress_keys (user_id, scope, key) VALUES ($u, $s, $k)",
            ("$u", userId), ("$s", scope), ("$k", key)) == 1;

    public int CountProgressKeys(string userId, string scope) =>
        (int)Scalar<long>("SELECT COUNT(*) FROM progress_keys WHERE user_id = $u AND scope = $s",
            ("$u", userId), ("$s", scope));

    public bool HasProgressKey(string userId, string scope, string key) =>
        Scalar<long>("SELECT EXISTS(SELECT 1 FROM progress_keys WHERE user_id = $u AND scope = $s AND key = $k)",
            ("$u", userId), ("$s", scope), ("$k", key)) == 1;

    private readonly SqliteConnection _connection;
    private SqliteTransaction? _transaction;

    public SqliteGameStore(string databasePath)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(databasePath));
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        _connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true,
            Pooling = false,
        }.ToString());
        _connection.Open();
        Migrate();
    }

    public long? GetBalance(string userId) =>
        Scalar<long?>("SELECT balance FROM players WHERE user_id = $u", ("$u", userId));

    public void SetBalance(string userId, long balance) => Execute("""
        INSERT INTO players (user_id, balance) VALUES ($u, $b)
        ON CONFLICT(user_id) DO UPDATE SET balance = excluded.balance
        """, ("$u", userId), ("$b", balance));

    public void SetDisplayName(string userId, string displayName) => Execute("""
        INSERT INTO players (user_id, display_name) VALUES ($u, $n)
        ON CONFLICT(user_id) DO UPDATE SET display_name = excluded.display_name
        """, ("$u", userId), ("$n", displayName));

    public IReadOnlyList<string> FindUserIdsByDisplayName(string displayName)
    {
        using var command = Command("SELECT user_id FROM players WHERE display_name = $n COLLATE NOCASE ORDER BY user_id",
            ("$n", displayName));
        using var reader = command.ExecuteReader();
        var ids = new List<string>();
        while (reader.Read())
            ids.Add(reader.GetString(0));
        return ids;
    }

    public bool PlayerExists(string userId) =>
        Scalar<long>("SELECT EXISTS(SELECT 1 FROM players WHERE user_id = $u)", ("$u", userId)) == 1;

    public DateOnly? GetLastDailyBonus(string userId)
    {
        var text = Scalar<string?>("SELECT last_daily_bonus FROM players WHERE user_id = $u", ("$u", userId));
        return text is null ? null : DateOnly.ParseExact(text, DateFormat, CultureInfo.InvariantCulture);
    }

    public void SetLastDailyBonus(string userId, DateOnly day) => Execute("""
        INSERT INTO players (user_id, last_daily_bonus) VALUES ($u, $d)
        ON CONFLICT(user_id) DO UPDATE SET last_daily_bonus = excluded.last_daily_bonus
        """, ("$u", userId), ("$d", day.ToString(DateFormat, CultureInfo.InvariantCulture)));

    public void AddOwnedItem(OwnedItem owned)
    {
        InTransaction(() =>
        {
            Execute("INSERT OR IGNORE INTO players (user_id) VALUES ($u)", ("$u", owned.UserId));
            var item = owned.Item;
            Execute("""
                INSERT INTO owned_items
                    (user_id, item_id, name, rarity, story, icon_key, starting_price, duration_ticks, price, won_at)
                VALUES ($u, $id, $name, $rarity, $story, $icon, $start, $dur, $price, $won)
                """,
                ("$u", owned.UserId), ("$id", item.Id), ("$name", item.Name), ("$rarity", (int)item.Rarity),
                ("$story", item.Story), ("$icon", item.IconKey), ("$start", item.StartingPrice),
                ("$dur", item.Duration.Ticks), ("$price", owned.Price),
                ("$won", owned.WonAt.ToString("O", CultureInfo.InvariantCulture)));
        });
    }

    public IReadOnlyList<OwnedItem> GetInventory(string userId)
    {
        using var command = Command("""
            SELECT item_id, name, rarity, story, icon_key, starting_price, duration_ticks, price, won_at
            FROM owned_items WHERE user_id = $u ORDER BY id
            """, ("$u", userId));
        using var reader = command.ExecuteReader();
        var items = new List<OwnedItem>();
        while (reader.Read())
        {
            var item = new AuctionItem(
                reader.GetString(0), reader.GetString(1), (Rarity)reader.GetInt32(2), reader.GetString(3),
                reader.GetString(4), reader.GetInt64(5), TimeSpan.FromTicks(reader.GetInt64(6)));
            items.Add(new OwnedItem(userId, item, reader.GetInt64(7),
                DateTimeOffset.ParseExact(reader.GetString(8), "O", CultureInfo.InvariantCulture)));
        }
        return items;
    }

    public IReadOnlyList<CollectorRank> GetTopCollectors(int count)
    {
        using var command = Command("""
            SELECT o.user_id,
                   COALESCE(p.display_name, o.user_id),
                   COUNT(*),
                   SUM(CASE WHEN o.rarity = $legendary THEN 1 ELSE 0 END)
            FROM owned_items o JOIN players p ON p.user_id = o.user_id
            GROUP BY o.user_id
            ORDER BY COUNT(*) DESC, 4 DESC, o.user_id
            LIMIT $n
            """, ("$legendary", (int)Rarity.Legendary), ("$n", count));
        using var reader = command.ExecuteReader();
        var ranks = new List<CollectorRank>();
        while (reader.Read())
            ranks.Add(new CollectorRank(reader.GetString(0), reader.GetString(1), reader.GetInt32(2), reader.GetInt32(3)));
        return ranks;
    }

    public IReadOnlyCollection<string> GetUsedItemNames()
    {
        using var command = Command("SELECT name FROM used_item_names");
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
            names.Add(reader.GetString(0));
        return names;
    }

    public void MarkItemNameUsed(string name) =>
        Execute("INSERT OR IGNORE INTO used_item_names (name) VALUES ($n)", ("$n", name));

    public bool DeletePlayer(string userId)
    {
        var deleted = 0;
        InTransaction(() =>
        {
            deleted += Execute("DELETE FROM owned_items WHERE user_id = $u", ("$u", userId));
            deleted += Execute("DELETE FROM progress_keys WHERE user_id = $u", ("$u", userId));
            deleted += Execute("DELETE FROM players WHERE user_id = $u", ("$u", userId));
        });
        return deleted > 0;
    }

    public void InTransaction(Action action)
    {
        if (_transaction is not null)
        {
            action(); // nested: part of the outer transaction
            return;
        }

        _transaction = _connection.BeginTransaction();
        try
        {
            action();
            _transaction.Commit();
        }
        catch
        {
            _transaction.Rollback();
            throw;
        }
        finally
        {
            _transaction.Dispose();
            _transaction = null;
        }
    }

    public void Dispose()
    {
        _transaction?.Dispose();
        _connection.Dispose();
    }

    private const string LegacyTestIds = """
        CREATE TEMP TABLE legacy_test_ids (id TEXT PRIMARY KEY);
        INSERT INTO legacy_test_ids VALUES
            ('sen'), ('kartal34'), ('mavi_bulut'), ('gece_kusu'), ('cayci_hasan'), ('pixel_ayse'),
            ('ruzgar'), ('kedi_sever'), ('zeytin'), ('yildiz_tozu'), ('efsane_mert');
        """;

    public IReadOnlyList<string> FindUserIdsWithPrefix(string prefix)
    {
        // substr instead of LIKE: no wildcard escaping, and case-sensitive.
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var table in new[] { "players", "owned_items", "progress_keys" })
        {
            using var command = Command(
                $"SELECT DISTINCT user_id FROM {table} WHERE substr(user_id, 1, length($p)) = $p", ("$p", prefix));
            using var reader = command.ExecuteReader();
            while (reader.Read())
                ids.Add(reader.GetString(0));
        }
        return ids.ToList();
    }

    private void Migrate()
    {
        var version = (int)Scalar<long>("PRAGMA user_version");
        for (var i = version; i < Migrations.Length; i++)
        {
            var target = i + 1;
            InTransaction(() =>
            {
                if (target == 3)
                    Execute(LegacyTestIds);
                Execute(Migrations[i]);
                Execute($"PRAGMA user_version = {target}");
            });
        }
    }

    private SqliteCommand Command(string sql, params (string Name, object? Value)[] parameters)
    {
        var command = _connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = _transaction;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    private int Execute(string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(sql, parameters);
        return command.ExecuteNonQuery();
    }

    private T Scalar<T>(string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(sql, parameters);
        var value = command.ExecuteScalar();
        if (value is null or DBNull)
            return default!;
        var type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        return (T)Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
    }
}
