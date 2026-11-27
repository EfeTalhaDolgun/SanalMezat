using SanalMezat.Core.Game;
using SanalMezat.Core.Live;

namespace SanalMezat.Simulation;

/// <summary>
/// ILiveEventSource backed by <see cref="SimulatedCrowd"/>. Emits events on a background
/// timer (like a real network adapter would) and accepts manually injected messages.
/// </summary>
public sealed class SimulatedLiveEventSource : ILiveEventSource
{
    private readonly SimulatedCrowd _crowd;
    private readonly TimeSpan _interval;
    private long _minimumNextBid = 100;
    private long _manualCounter;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public SimulatedLiveEventSource(int seed, TimeSpan interval)
    {
        _crowd = new SimulatedCrowd(seed);
        _interval = interval;
    }

    public event Action<LiveEvent>? EventReceived;

    /// <summary>When false, only manually injected events are emitted.</summary>
    public bool CrowdEnabled { get; set; } = true;

    /// <summary>Hint so fake bids stay realistic. Safe to call from any thread.</summary>
    public void SetMinimumNextBid(long amount) => Interlocked.Exchange(ref _minimumNextBid, amount);

    /// <summary>A message from the local tester; it plays as the test player "test:&lt;name&gt;".</summary>
    public void InjectChat(string name, string text) =>
        EventReceived?.Invoke(new ChatMessageEvent(NextManualId(), TestPlayers.IdFor(name), name, text));

    public void InjectGift(string name, string giftName, int count) =>
        EventReceived?.Invoke(new GiftEvent(NextManualId(), TestPlayers.IdFor(name), name, giftName, count));

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_loop is not null)
            return Task.CompletedTask;

        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = _cts.Token;
        // Task.Run: never capture the caller's (e.g. Godot main thread) SynchronizationContext.
        _loop = Task.Run(() => RunAsync(token), CancellationToken.None);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (_cts is null || _loop is null)
            return;

        await _cts.CancelAsync().ConfigureAwait(false);
        try { await _loop.ConfigureAwait(false); } catch (OperationCanceledException) { }
        _cts.Dispose();
        _cts = null;
        _loop = null;
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    private async Task RunAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(_interval);
        while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
        {
            if (!CrowdEnabled)
                continue;

            LiveEvent next;
            lock (_crowd)
                next = _crowd.Next(Interlocked.Read(ref _minimumNextBid));
            EventReceived?.Invoke(next);
        }
    }

    private string NextManualId() => $"manual-{Interlocked.Increment(ref _manualCounter)}";
}
