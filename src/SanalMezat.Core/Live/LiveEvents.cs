namespace SanalMezat.Core.Live;

/// <summary>
/// Platform-neutral live stream event. Adapters (simulator, TikTok, ...) translate
/// their own data into these records; GameCore never sees platform types.
/// </summary>
public abstract record LiveEvent(string EventId, string UserId, string DisplayName);

public sealed record ChatMessageEvent(string EventId, string UserId, string DisplayName, string Text)
    : LiveEvent(EventId, UserId, DisplayName);

/// <summary>A platform gift. Only ever triggers thanks/effects; never grants Altın or advantages.</summary>
public sealed record GiftEvent(string EventId, string UserId, string DisplayName, string GiftName, int Count)
    : LiveEvent(EventId, UserId, DisplayName);

/// <summary>Source of live events. Implementations may raise events from any thread.</summary>
public interface ILiveEventSource : IAsyncDisposable
{
    event Action<LiveEvent>? EventReceived;
    Task StartAsync(CancellationToken cancellationToken = default);
    Task StopAsync();
}
