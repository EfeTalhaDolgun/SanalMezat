namespace SanalMezat.Core.Auctions;

public sealed record AuctionRules(
    long StartingPrice,
    long MinIncrement,
    TimeSpan Duration,
    TimeSpan AntiSnipeWindow,
    TimeSpan AntiSnipeExtension,
    TimeSpan BidCooldown);

public sealed record Bid(string UserId, long Amount);

public sealed record AuctionOutcome(string ItemId, Bid? WinningBid);

public enum AuctionStatus { Running, Finished, Cancelled }

public enum BidRejection { None, NotRunning, BelowMinimum, InsufficientGold, Cooldown, AlreadyLeading, Paused }

/// <summary>
/// A single highest-bid-wins auction. No randomness: the highest valid bid at the end wins.
/// Time is always passed in, so the class is deterministic and testable.
/// </summary>
public sealed class Auction
{
    private readonly AuctionRules _rules;
    private readonly Dictionary<string, DateTimeOffset> _lastBidAt = new();

    public Auction(string itemId, AuctionRules rules, DateTimeOffset startedAt)
    {
        ItemId = itemId;
        _rules = rules;
        EndsAt = startedAt + rules.Duration;
    }

    public string ItemId { get; }
    public AuctionStatus Status { get; private set; } = AuctionStatus.Running;
    public DateTimeOffset EndsAt { get; private set; }
    public Bid? HighestBid { get; private set; }

    private DateTimeOffset? _pausedAt;

    public bool IsPaused => _pausedAt is not null;

    /// <summary>Freezes the clock: no bids, no ending, until <see cref="Resume"/>.</summary>
    public void Pause(DateTimeOffset now)
    {
        if (Status == AuctionStatus.Running && _pausedAt is null)
            _pausedAt = now;
    }

    /// <summary>Unfreezes the clock; the paused time is added to the end time.</summary>
    public void Resume(DateTimeOffset now)
    {
        if (_pausedAt is not { } pausedAt)
            return;
        EndsAt += now - pausedAt;
        _pausedAt = null;
    }

    public long MinimumNextBid => HighestBid is null
        ? _rules.StartingPrice
        : HighestBid.Amount + _rules.MinIncrement;

    public BidRejection PlaceBid(string userId, long amount, long availableGold, DateTimeOffset now)
    {
        if (Status != AuctionStatus.Running)
            return BidRejection.NotRunning;
        if (IsPaused)
            return BidRejection.Paused;
        if (now >= EndsAt)
            return BidRejection.NotRunning;
        if (HighestBid?.UserId == userId)
            return BidRejection.AlreadyLeading;
        if (_lastBidAt.TryGetValue(userId, out var last) && now - last < _rules.BidCooldown)
            return BidRejection.Cooldown;
        if (amount < MinimumNextBid)
            return BidRejection.BelowMinimum;
        if (amount > availableGold)
            return BidRejection.InsufficientGold;

        HighestBid = new Bid(userId, amount);
        _lastBidAt[userId] = now;

        if (EndsAt - now <= _rules.AntiSnipeWindow)
        {
            var extended = now + _rules.AntiSnipeExtension;
            if (extended > EndsAt)
                EndsAt = extended;
        }

        return BidRejection.None;
    }

    /// <summary>Advances time. Returns the outcome exactly once, when the auction ends.</summary>
    public AuctionOutcome? Tick(DateTimeOffset now)
    {
        if (Status != AuctionStatus.Running || IsPaused || now < EndsAt)
            return null;

        Status = AuctionStatus.Finished;
        return new AuctionOutcome(ItemId, HighestBid);
    }

    public void Cancel()
    {
        if (Status == AuctionStatus.Running)
            Status = AuctionStatus.Cancelled;
    }
}
