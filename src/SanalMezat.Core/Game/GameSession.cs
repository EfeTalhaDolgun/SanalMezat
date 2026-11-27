using SanalMezat.Core.Auctions;
using SanalMezat.Core.Commands;
using SanalMezat.Core.Items;
using SanalMezat.Core.Live;
using SanalMezat.Core.Moderation;

namespace SanalMezat.Core.Game;

/// <summary>
/// Turns platform-neutral live events and host actions into game actions and notifications.
/// Not thread-safe: call from a single (game) thread.
/// </summary>
public sealed class GameSession
{
    private const int DedupeCapacity = 2048;

    private readonly AuctionRules _rules;
    private readonly ContentFilter _filter;
    private readonly Dictionary<string, string> _displayNames = new();
    private readonly HashSet<string> _players = new();
    private readonly HashSet<string> _seenEventIds = new();
    private readonly Queue<string> _seenOrder = new();
    private AuctionItem? _currentItem;

    public GameSession(AuctionHouse auctions, AuctionRules rules, ContentFilter? filter = null)
    {
        Auctions = auctions;
        _rules = rules;
        _filter = filter ?? ContentFilter.Empty;
    }

    public AuctionHouse Auctions { get; }

    public bool IsPaused { get; private set; }

    /// <summary>Opens bidding on an item. Rarity sets the base price/duration; the mode adjusts them.</summary>
    public IReadOnlyList<GameNotification> StartAuction(AuctionItem item, DateTimeOffset now,
        AuctionMode mode = AuctionMode.Normal)
    {
        var (price, duration) = AuctionModes.Shape(mode, item.StartingPrice, item.Duration);
        var rules = _rules with { StartingPrice = price, Duration = duration };
        var auction = Auctions.Start(item.Id, rules, now);
        _currentItem = item;
        if (IsPaused)
            auction.Pause(now);
        return [new AuctionStarted(item, auction.EndsAt, mode)];
    }

    public IReadOnlyList<GameNotification> Handle(LiveEvent liveEvent, DateTimeOffset now)
    {
        if (!MarkSeen(liveEvent.EventId))
            return [];

        var name = _filter.SafeDisplayName(liveEvent.UserId, liveEvent.DisplayName);
        _displayNames[liveEvent.UserId] = name;

        return liveEvent switch
        {
            ChatMessageEvent chat => HandleChat(chat.UserId, name, chat.Text, now),
            GiftEvent gift => [new GiftReceived(gift.UserId, name, gift.GiftName, gift.Count)],
            _ => [],
        };
    }

    public IReadOnlyList<GameNotification> Tick(DateTimeOffset now)
    {
        var outcome = Auctions.Tick(now);
        if (outcome is null)
            return [];

        var winner = outcome.WinningBid is { } bid
            ? new Winner(bid.UserId, DisplayNameOf(bid.UserId), bid.Amount)
            : null;
        return [new AuctionEnded(_currentItem!, winner)];
    }

    public string DisplayNameOf(string userId) =>
        _displayNames.TryGetValue(userId, out var name) ? name : userId;

    // ---- Host controls ------------------------------------------------------------

    public IReadOnlyList<GameNotification> HostMessage(string text) =>
        string.IsNullOrWhiteSpace(text) ? [] : [new HostAnnouncement(text.Trim())];

    public IReadOnlyList<GameNotification> Pause(DateTimeOffset now)
    {
        if (IsPaused)
            return [];
        IsPaused = true;
        Auctions.Current?.Pause(now);
        return [new GamePaused()];
    }

    public IReadOnlyList<GameNotification> Resume(DateTimeOffset now)
    {
        if (!IsPaused)
            return [];
        IsPaused = false;
        var auction = Auctions.Current;
        auction?.Resume(now);
        var endsAt = auction?.Status == AuctionStatus.Running ? auction.EndsAt : (DateTimeOffset?)null;
        return [new GameResumed(endsAt)];
    }

    /// <summary>Cancels the running round. Nobody is charged and nobody wins.</summary>
    public IReadOnlyList<GameNotification> CancelAuction()
    {
        if (Auctions.Current is not { Status: AuctionStatus.Running } auction)
            return [];
        auction.Cancel();
        return [new AuctionCancelled(_currentItem!)];
    }

    /// <summary>Free, public bonus: every player who has bid this session gets the same amount.</summary>
    public IReadOnlyList<GameNotification> GrantBonus(long amount)
    {
        foreach (var player in _players)
            Auctions.Ledger.Credit(player, amount);
        return [new BonusGranted(amount, _players.Count)];
    }

    // ---- Internals ----------------------------------------------------------------

    private IReadOnlyList<GameNotification> HandleChat(string userId, string name, string text, DateTimeOffset now)
    {
        if (!BidCommandParser.TryParse(text, out var amount))
            return [];

        var endsBefore = Auctions.Current?.EndsAt;
        var result = Auctions.PlaceBid(userId, amount, now);
        if (result != BidRejection.None)
            return [new BidRejected(userId, name, amount, result)];

        _players.Add(userId); // only real, accepted bids count as playing (bonus eligibility)
        var endsAt = Auctions.Current!.EndsAt;
        return [new BidAccepted(userId, name, amount, endsAt, endsAt != endsBefore)];
    }

    private bool MarkSeen(string eventId)
    {
        if (!_seenEventIds.Add(eventId))
            return false;

        _seenOrder.Enqueue(eventId);
        if (_seenOrder.Count > DedupeCapacity)
            _seenEventIds.Remove(_seenOrder.Dequeue());
        return true;
    }
}
