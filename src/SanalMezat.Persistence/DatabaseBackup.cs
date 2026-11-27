using System.Globalization;
using Microsoft.Data.Sqlite;

namespace SanalMezat.Persistence;

/// <summary>
/// Copies the game database to a timestamped file (SQLite online backup, so the copy is always
/// consistent) and keeps only the newest few. Run it at startup, before the game opens the store.
/// </summary>
public static class DatabaseBackup
{
    private const string Prefix = "sanalmezat-";
    private const string Extension = ".db";

    /// <returns>The backup's path, or null if there is no database yet.</returns>
    public static string? Create(string databasePath, string backupDirectory, DateTimeOffset now, int keep)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(keep);
        if (!File.Exists(databasePath))
            return null;

        Directory.CreateDirectory(backupDirectory);
        var stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var target = Path.Combine(backupDirectory, Prefix + stamp + Extension);
        for (var n = 2; File.Exists(target); n++)
            target = Path.Combine(backupDirectory, $"{Prefix}{stamp}-{n}{Extension}");

        using (var source = Open(databasePath, SqliteOpenMode.ReadOnly))
        using (var copy = Open(target, SqliteOpenMode.ReadWriteCreate))
            source.BackupDatabase(copy);

        Prune(backupDirectory, keep);
        return target;
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
        }.ToString());
        connection.Open();
        return connection;
    }

    private static void Prune(string backupDirectory, int keep)
    {
        // Timestamped names sort chronologically (without the extension, a same-second "-2"
        // sorts after its sibling).
        var backups = Directory.GetFiles(backupDirectory, Prefix + "*" + Extension)
            .OrderByDescending(Path.GetFileNameWithoutExtension, StringComparer.Ordinal)
            .ToList();
        foreach (var old in backups.Skip(keep))
            File.Delete(old);
    }
}
