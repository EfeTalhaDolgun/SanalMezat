using SanalMezat.Core.Auctions;
using SanalMezat.Core.Commands;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Storage;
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

    private const int RecentItemsShown = 3;

    private readonly AuctionRules _rules;
    private readonly ContentFilter _filter;
    private readonly EconomyOptions _economy;
    private readonly Dictionary<string, string> _displayNames = new();
    private readonly HashSet<string> _players = new();
    private readonly HashSet<string> _seenEventIds = new();
    private readonly Queue<string> _seenOrder = new();
    private AuctionItem? _currentItem;

    public GameSession(AuctionHouse auctions, AuctionRules rules, ContentFilter? filter = null,
        EconomyOptions? economy = null)
    {
        Auctions = auctions;
        _rules = rules;
        _filter = filter ?? ContentFilter.Empty;
        _economy = economy ?? new EconomyOptions();
    }

    public AuctionHouse Auctions { get; }

    private GoldLedger Ledger => Auctions.Ledger;

    private IGameStore Store => Auctions.Ledger.Store;

    public IReadOnlyList<CollectorRank> TopCollectors(int count) => Store.GetTopCollectors(count);

    public bool IsPaused { get; private set; }

    /// <summary>Opens bidding on an item. Rarity sets the base price/duration; the mode adjusts them.</summary>
    public IReadOnlyList<GameNotification> StartAuction(AuctionItem item, DateTimeOffset now,
        AuctionMode mode = AuctionMode.Normal)
    {
        var (price, duration) = AuctionModes.Shape(mode, item.StartingPrice, item.Duration);
        var rules = _rules with { StartingPrice = price, Duration = duration };
        var auction = Auctions.Start(item.Id, rules, now);
        _currentItem = item;
        Store.MarkItemNameUsed(item.Name);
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
        AuctionOutcome? outcome = null;
        // Charging the winner and handing over the item happen together or not at all.
        Store.InTransaction(() =>
        {
            outcome = Auctions.Tick(now);
            if (outcome?.WinningBid is { } win)
                Store.AddOwnedItem(new OwnedItem(win.UserId, _currentItem!, win.Amount, now));
        });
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
        Store.InTransaction(() =>
        {
            foreach (var player in _players)
                Ledger.Credit(player, amount);
        });
        return [new BonusGranted(amount, _players.Count)];
    }

    /// <summary>Deletes everything stored about a player (by the name shown on screen).</summary>
    public IReadOnlyList<GameNotification> DeletePlayerData(string displayName)
    {
        var userId = Store.FindUserIdByDisplayName(displayName);
        if (userId is null)
            return [new PlayerNotFound(displayName)];
        if (Auctions.Current is { Status: AuctionStatus.Running, HighestBid: { } lead } && lead.UserId == userId)
            return [new PlayerDeletionBlocked(displayName)];

        Store.DeletePlayer(userId);
        _players.Remove(userId);
        _displayNames.Remove(userId);
        return [new PlayerDataDeleted(displayName)];
    }

    // ---- Internals ----------------------------------------------------------------

    private IReadOnlyList<GameNotification> HandleChat(string userId, string name, string text, DateTimeOffset now)
    {
        switch (NormalizeCommand(text))
        {
            case "!bakiye":
                return [new BalanceShown(userId, name, Ledger.GetBalance(userId))];
            case "!envanter":
                var items = Store.GetInventory(userId);
                return [new InventoryShown(userId, name, items.Count,
                    items.Count(i => i.Item.Rarity == Rarity.Legendary),
                    items.TakeLast(RecentItemsShown).Select(i => i.Item.Name).ToList())];
        }

        if (!BidCommandParser.TryParse(text, out var amount))
            return [];

        // Daily bonus is credited first so it can be used for this bid, and undone if the bid fails:
        // only a real, accepted bid counts as playing today.
        var today = _economy.DayOf(now);
        var bonusDue = _economy.DailyBonus > 0 && Store.GetLastDailyBonus(userId) != today;
        if (bonusDue)
            Ledger.Credit(userId, _economy.DailyBonus);

        var endsBefore = Auctions.Current?.EndsAt;
        var result = Auctions.PlaceBid(userId, amount, now);
        if (result != BidRejection.None)
        {
            if (bonusDue)
                Ledger.TryDebit(userId, _economy.DailyBonus);
            return [new BidRejected(userId, name, amount, result)];
        }

        _players.Add(userId); // only accepted bids count as playing (bonus eligibility)
        Store.SetDisplayName(userId, name);
        var notes = new List<GameNotification>(2);
        if (bonusDue)
        {
            Store.SetLastDailyBonus(userId, today);
            notes.Add(new DailyBonusGranted(userId, name, _economy.DailyBonus));
        }

        var endsAt = Auctions.Current!.EndsAt;
        notes.Add(new BidAccepted(userId, name, amount, endsAt, endsAt != endsBefore));
        return notes;
    }

    private static string NormalizeCommand(string text) =>
        text.Trim().ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")).Replace('ı', 'i');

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
