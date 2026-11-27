using SanalMezat.Core.Game;

namespace SanalMezat.Core.Tests;

public class IntermissionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 28, 20, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Preview = TimeSpan.FromSeconds(5);

    private static DateTimeOffset At(double seconds) => T0.AddSeconds(seconds);

    [Fact]
    public void Next_round_is_due_after_the_preview()
    {
        var timer = new Intermission(Preview);
        timer.Begin(At(0));

        Assert.True(timer.IsWaiting);
        Assert.False(timer.IsDue(At(4.9)));
        Assert.True(timer.IsDue(At(5)));
    }

    [Fact]
    public void Nothing_is_due_without_an_intermission()
    {
        var timer = new Intermission(Preview);
        Assert.False(timer.IsWaiting);
        Assert.False(timer.IsDue(At(100)));
    }

    [Fact]
    public void Pausing_freezes_the_countdown()
    {
        var timer = new Intermission(Preview);
        timer.Begin(At(0));
        timer.Pause(At(2));

        Assert.False(timer.IsDue(At(60)));
        Assert.Equal(TimeSpan.FromSeconds(3), timer.Remaining(At(60)));

        timer.Resume(At(60));
        Assert.False(timer.IsDue(At(62.9)));
        Assert.True(timer.IsDue(At(63)));
    }

    [Fact]
    public void Begun_while_paused_counts_the_full_preview_after_resume()
    {
        // e.g. the host cancels a round while the game is paused
        var timer = new Intermission(Preview);
        timer.Pause(At(0));
        timer.Begin(At(30));

        Assert.Equal(Preview, timer.Remaining(At(45)));
        timer.Resume(At(50));
        Assert.False(timer.IsDue(At(54.9)));
        Assert.True(timer.IsDue(At(55)));
    }

    [Fact]
    public void A_replaced_item_gets_a_full_preview_again()
    {
        // e.g. a poll winner replaces the previewed item just as the countdown runs out
        var timer = new Intermission(Preview);
        timer.Begin(At(0));
        timer.ShowAgain(At(10));

        Assert.False(timer.IsDue(At(14.9)));
        Assert.True(timer.IsDue(At(15)));
    }

    [Fact]
    public void Showing_again_never_shortens_the_wait()
    {
        var timer = new Intermission(Preview);
        timer.Begin(At(0));
        timer.Pause(At(1));
        timer.ShowAgain(At(2)); // still 4 s left of the frozen countdown, more than nothing
        timer.Resume(At(2));

        Assert.False(timer.IsDue(At(6.9)));
        Assert.True(timer.IsDue(At(7)));
    }

    [Fact]
    public void Showing_again_outside_an_intermission_does_nothing()
    {
        var timer = new Intermission(Preview);
        timer.ShowAgain(At(0));
        Assert.False(timer.IsWaiting);
    }

    [Fact]
    public void End_stops_waiting()
    {
        var timer = new Intermission(Preview);
        timer.Begin(At(0));
        timer.End();

        Assert.False(timer.IsWaiting);
        Assert.False(timer.IsDue(At(10)));
    }
}
