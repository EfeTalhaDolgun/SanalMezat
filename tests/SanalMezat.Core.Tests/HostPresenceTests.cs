using SanalMezat.Core.Game;

namespace SanalMezat.Core.Tests;

public class HostPresenceTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Host_is_present_right_after_activity()
    {
        var presence = new HostPresence(TimeSpan.FromMinutes(15), T0);
        Assert.False(presence.IsAway(T0.AddMinutes(14)));
    }

    [Fact]
    public void Host_is_away_after_the_timeout_without_activity()
    {
        var presence = new HostPresence(TimeSpan.FromMinutes(15), T0);
        Assert.True(presence.IsAway(T0.AddMinutes(15)));
    }

    [Fact]
    public void Activity_resets_the_timer()
    {
        var presence = new HostPresence(TimeSpan.FromMinutes(15), T0);
        presence.Touch(T0.AddMinutes(10));

        Assert.False(presence.IsAway(T0.AddMinutes(24)));
        Assert.True(presence.IsAway(T0.AddMinutes(25)));
    }

    [Fact]
    public void Warning_window_starts_before_the_timeout()
    {
        var presence = new HostPresence(TimeSpan.FromMinutes(15), T0, warnBefore: TimeSpan.FromMinutes(2));

        Assert.False(presence.ShouldWarn(T0.AddMinutes(12)));
        Assert.True(presence.ShouldWarn(T0.AddMinutes(13)));
        Assert.False(presence.ShouldWarn(T0.AddMinutes(15))); // already away
    }
}
