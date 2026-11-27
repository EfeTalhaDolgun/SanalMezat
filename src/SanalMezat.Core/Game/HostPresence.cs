namespace SanalMezat.Core.Game;

/// <summary>
/// The stream is never left unattended: if the host does nothing in the panel for the
/// timeout, the game is paused until they come back. A warning comes shortly before.
/// </summary>
public sealed class HostPresence
{
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _warnBefore;
    private DateTimeOffset _lastActivity;

    public HostPresence(TimeSpan timeout, DateTimeOffset now, TimeSpan? warnBefore = null)
    {
        _timeout = timeout;
        _warnBefore = warnBefore ?? TimeSpan.FromMinutes(2);
        _lastActivity = now;
    }

    public void Touch(DateTimeOffset now) => _lastActivity = now;

    public bool IsAway(DateTimeOffset now) => now - _lastActivity >= _timeout;

    public bool ShouldWarn(DateTimeOffset now) => !IsAway(now) && now - _lastActivity >= _timeout - _warnBefore;
}
