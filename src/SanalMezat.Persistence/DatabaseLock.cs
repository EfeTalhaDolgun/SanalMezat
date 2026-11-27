namespace SanalMezat.Persistence;

/// <summary>
/// Keeps a second copy of the game away from a database that is already in use (two copies would
/// run two rounds on the same players). Holds "&lt;database&gt;.lock" open without sharing; Windows
/// releases it when the process exits, even after a crash, so a stale lock can never block a start.
/// </summary>
public sealed class DatabaseLock : IDisposable
{
    private readonly FileStream _stream;

    private DatabaseLock(FileStream stream) => _stream = stream;

    /// <returns>The held lock, or null if another running copy holds it.</returns>
    public static DatabaseLock? TryAcquire(string databasePath)
    {
        var path = Path.GetFullPath(databasePath) + ".lock";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            return new DatabaseLock(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        }
        catch (IOException)
        {
            return null; // sharing violation: in use by another copy
        }
    }

    public void Dispose() => _stream.Dispose();
}
