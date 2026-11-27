using Microsoft.Data.Sqlite;
using SanalMezat.Persistence;

namespace SanalMezat.Core.Tests;

public sealed class DatabaseBackupTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 28, 20, 0, 0, TimeSpan.Zero);

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sanalmezat-backup-{Guid.NewGuid():N}");
    private readonly string _database;
    private readonly string _backups;

    public DatabaseBackupTests()
    {
        Directory.CreateDirectory(_root);
        _database = Path.Combine(_root, "sanalmezat.db");
        _backups = Path.Combine(_root, "yedekler");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    private void CreateDatabaseWithPlayer(string userId, long balance)
    {
        using var store = new SqliteGameStore(_database);
        store.SetBalance(userId, balance);
    }

    [Fact]
    public void Backup_is_a_complete_readable_copy()
    {
        CreateDatabaseWithPlayer("ali", 750);

        var path = DatabaseBackup.Create(_database, _backups, T0, keep: 5);

        Assert.NotNull(path);
        Assert.Equal(Path.Combine(_backups, "sanalmezat-20261128-200000.db"), path);
        using var copy = new SqliteGameStore(path);
        Assert.Equal(750, copy.GetBalance("ali"));
    }

    [Fact]
    public void Missing_database_means_nothing_to_back_up()
    {
        Assert.Null(DatabaseBackup.Create(_database, _backups, T0, keep: 5));
        Assert.False(File.Exists(_database));
    }

    [Fact]
    public void Keeps_only_the_newest_backups_and_ignores_other_files()
    {
        CreateDatabaseWithPlayer("ali", 750);
        Directory.CreateDirectory(_backups);
        var unrelated = Path.Combine(_backups, "notlar.txt");
        File.WriteAllText(unrelated, "dokunma");

        for (var i = 0; i < 5; i++)
            DatabaseBackup.Create(_database, _backups, T0.AddMinutes(i), keep: 3);

        var kept = Directory.GetFiles(_backups, "sanalmezat-*.db").Select(Path.GetFileName).Order().ToList();
        Assert.Equal(["sanalmezat-20261128-200200.db", "sanalmezat-20261128-200300.db", "sanalmezat-20261128-200400.db"], kept);
        Assert.True(File.Exists(unrelated));
    }

    [Fact]
    public void Two_backups_in_the_same_second_do_not_overwrite_each_other()
    {
        CreateDatabaseWithPlayer("ali", 750);

        var first = DatabaseBackup.Create(_database, _backups, T0, keep: 5);
        var second = DatabaseBackup.Create(_database, _backups, T0, keep: 5);

        Assert.NotEqual(first, second);
        Assert.True(File.Exists(first));
        Assert.True(File.Exists(second));
    }
}
