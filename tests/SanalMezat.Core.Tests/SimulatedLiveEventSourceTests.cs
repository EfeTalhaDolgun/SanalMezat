using SanalMezat.Core.Live;
using SanalMezat.Simulation;

namespace SanalMezat.Core.Tests;

public class SimulatedLiveEventSourceTests
{
    /// <summary>Like a game-engine main thread: posted work only runs when pumped (never, here).</summary>
    private sealed class NeverPumpedContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) { }
    }

    // Blocking is the point of this test: the game calls Stop synchronously on its main thread.
#pragma warning disable xUnit1031
    [Fact]
    public void Stop_can_block_on_a_thread_with_a_synchronization_context()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new NeverPumpedContext());
        try
        {
            var source = new SimulatedLiveEventSource(seed: 1, interval: TimeSpan.FromMilliseconds(10));
            source.StartAsync().GetAwaiter().GetResult();
            Thread.Sleep(50);

            var stopped = source.StopAsync().Wait(TimeSpan.FromSeconds(2));

            Assert.True(stopped, "StopAsync deadlocked waiting on the captured context");
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }
#pragma warning restore xUnit1031

    [Fact]
    public async Task Emits_crowd_events_while_running()
    {
        await using var source = new SimulatedLiveEventSource(seed: 1, interval: TimeSpan.FromMilliseconds(5));
        var received = new TaskCompletionSource<LiveEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        source.EventReceived += e => received.TrySetResult(e);

        await source.StartAsync();

        var first = await received.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.StartsWith("sim-", first.EventId);
    }

    [Fact]
    public async Task Injected_messages_come_from_a_test_player()
    {
        await using var source = new SimulatedLiveEventSource(seed: 1, interval: TimeSpan.FromHours(1));
        var received = new List<LiveEvent>();
        source.EventReceived += received.Add;

        source.InjectChat("sen", "!500");
        source.InjectGift("sen", "Rose", 1);

        Assert.All(received, e =>
        {
            Assert.Equal("test:sen", e.UserId);
            Assert.Equal("sen", e.DisplayName);
        });
        Assert.Equal(2, received.Count);
    }
}
