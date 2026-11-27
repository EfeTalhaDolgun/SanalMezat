using SanalMezat.Core.Auctions;
using SanalMezat.Core.Commands;
using SanalMezat.Core.Live;

namespace SanalMezat.Core.Game;

/// <summary>
/// Turns platform-neutral live events into game actions and notifications.
/// Not thread-safe: call from a single (game) thread.
/// </summary>
public sealed class GameSession
{
    private const int DedupeCapacity = 2048;

    private readonly AuctionRules _rules;
    private readonly Dictionary<string, string> _displayNames = new();
    private readonly HashSet<string> _seenEventIds = new();
    private readonly Queue<string> _seenOrder = new();
    private string _currentItemName = "";

    public GameSession(AuctionHouse auctions, AuctionRules rules)
    {
        Auctions = auctions;
        _rules = rules;
    }

    public AuctionHouse Auctions { get; }

    public IReadOnlyList<GameNotification> StartAuction(string itemId, string itemName, DateTimeOffset now)
    {
        var auction = Auctions.Start(itemId, _rules, now);
        _currentItemName = itemName;
        return [new AuctionStarted(itemId, itemName, _rules.StartingPrice, auction.EndsAt)];
    }

    public IReadOnlyList<GameNotification> Handle(LiveEvent liveEvent, DateTimeOffset now)
    {
        if (!MarkSeen(liveEvent.EventId))
            return [];

        _displayNames[liveEvent.UserId] = liveEvent.DisplayName;

        return liveEvent switch
        {
            ChatMessageEvent chat => HandleChat(chat, now),
            GiftEvent gift => [new GiftReceived(gift.UserId, gift.DisplayName, gift.GiftName, gift.Count)],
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
        return [new AuctionEnded(outcome.ItemId, _currentItemName, winner)];
    }

    public string DisplayNameOf(string userId) =>
        _displayNames.TryGetValue(userId, out var name) ? name : userId;

    private IReadOnlyList<GameNotification> HandleChat(ChatMessageEvent chat, DateTimeOffset now)
    {
        if (!BidCommandParser.TryParse(chat.Text, out var amount))
            return [];

        var endsBefore = Auctions.Current?.EndsAt;
        var result = Auctions.PlaceBid(chat.UserId, amount, now);
        if (result != BidRejection.None)
            return [new BidRejected(chat.UserId, chat.DisplayName, amount, result)];

        var endsAt = Auctions.Current!.EndsAt;
        return [new BidAccepted(chat.UserId, chat.DisplayName, amount, endsAt, endsAt != endsBefore)];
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
