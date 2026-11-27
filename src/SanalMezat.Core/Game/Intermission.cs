namespace SanalMezat.Core.Game;

/// <summary>
/// The break between rounds, while the next item is shown in full ("SIRADAKİ") before bidding
/// opens. The countdown freezes while the game is paused, and an item that replaces the
/// previewed one (e.g. a poll winner) always gets the full preview time again.
/// </summary>
public sealed class Intermission
{
    private readonly TimeSpan _preview;
    private DateTimeOffset? _startsAt;
    private DateTimeOffset? _pausedAt;

    public Intermission(TimeSpan preview)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(preview, TimeSpan.Zero);
        _preview = preview;
    }

    /// <summary>True between the end of one round and the start of the next.</summary>
    public bool IsWaiting => _startsAt is not null;

    public bool IsPaused => _pausedAt is not null;

    /// <summary>Starts the preview countdown for the next item.</summary>
    public void Begin(DateTimeOffset now) => _startsAt = Clock(now) + _preview;

    /// <summary>The previewed item changed: viewers get the full preview again (never less than now).</summary>
    public void ShowAgain(DateTimeOffset now)
    {
        if (_startsAt is not { } startsAt)
            return;
        var fresh = Clock(now) + _preview;
        if (fresh > startsAt)
            _startsAt = fresh;
    }

    /// <summary>The round started (or the intermission is otherwise over).</summary>
    public void End() => _startsAt = null;

    public void Pause(DateTimeOffset now) => _pausedAt ??= now;

    public void Resume(DateTimeOffset now)
    {
        if (_pausedAt is not { } pausedAt)
            return;
        if (_startsAt is { } startsAt)
            _startsAt = startsAt + (now - pausedAt);
        _pausedAt = null;
    }

    public bool IsDue(DateTimeOffset now) => !IsPaused && _startsAt is { } startsAt && now >= startsAt;

    /// <summary>Time left until bidding opens; frozen while paused.</summary>
    public TimeSpan Remaining(DateTimeOffset now) =>
        _startsAt is { } startsAt && startsAt > Clock(now) ? startsAt - Clock(now) : TimeSpan.Zero;

    private DateTimeOffset Clock(DateTimeOffset now) => _pausedAt ?? now;
}
