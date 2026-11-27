using SanalMezat.Core.Economy;

namespace SanalMezat.Core.Auctions;

/// <summary>Runs one auction at a time and charges only the winner.</summary>
public sealed class AuctionHouse
{
    private readonly GoldLedger _ledger;

    public AuctionHouse(GoldLedger ledger) => _ledger = ledger;

    public GoldLedger Ledger => _ledger;

    public Auction? Current { get; private set; }

    public Auction Start(string itemId, AuctionRules rules, DateTimeOffset now)
    {
        Current?.Cancel();
        Current = new Auction(itemId, rules, now);
        return Current;
    }

    /// <param name="pendingCredit">Altın the player is about to receive (e.g. daily bonus) but that is not stored yet.</param>
    public BidRejection PlaceBid(string userId, long amount, DateTimeOffset now, long pendingCredit = 0) =>
        Current is null
            ? BidRejection.NotRunning
            : Current.PlaceBid(userId, amount, _ledger.GetBalance(userId) + pendingCredit, now);

    public AuctionOutcome? Tick(DateTimeOffset now)
    {
        var outcome = Current?.Tick(now);
        if (outcome?.WinningBid is { } win && !_ledger.TryDebit(win.UserId, win.Amount))
            throw new InvalidOperationException(
                $"Winner {win.UserId} can no longer cover {win.Amount} Altın.");
        return outcome;
    }
}
