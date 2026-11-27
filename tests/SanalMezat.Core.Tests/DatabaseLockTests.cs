using SanalMezat.Persistence;

namespace SanalMezat.Core.Tests;

/// <summary>Only one running game may use a database; a second copy must not open it.</summary>
public sealed class DatabaseLockTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"sanalmezat-lock-{Guid.NewGuid():N}");
    private readonly string _database;

    public DatabaseLockTests()
    {
        Directory.CreateDirectory(_root);
        _database = Path.Combine(_root, "sanalmezat.db");
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void First_copy_gets_the_lock()
    {
        using var held = DatabaseLock.TryAcquire(_database);
        Assert.NotNull(held);
    }

    [Fact]
    public void Second_copy_is_refused_while_the_first_runs()
    {
        using var first = DatabaseLock.TryAcquire(_database);

        Assert.Null(DatabaseLock.TryAcquire(_database));
    }

    [Fact]
    public void Lock_is_free_again_after_the_first_copy_exits()
    {
        DatabaseLock.TryAcquire(_database)!.Dispose();

        using var again = DatabaseLock.TryAcquire(_database);
        Assert.NotNull(again);
    }

    [Fact]
    public void Different_databases_do_not_block_each_other()
    {
        using var first = DatabaseLock.TryAcquire(_database);
        using var other = DatabaseLock.TryAcquire(Path.Combine(_root, "diger.db"));

        Assert.NotNull(other);
    }

    [Fact]
    public void Works_before_the_database_folder_exists()
    {
        var fresh = Path.Combine(_root, "yeni", "sanalmezat.db");

        using var held = DatabaseLock.TryAcquire(fresh);

        Assert.NotNull(held);
    }
}
