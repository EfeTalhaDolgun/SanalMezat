using SanalMezat.Core.Auctions;

namespace SanalMezat.Core.Game;

/// <summary>Things that happened in the game, for the UI / announcer to present.</summary>
public abstract record GameNotification;

public sealed record AuctionStarted(string ItemId, string ItemName, long StartingPrice, DateTimeOffset EndsAt)
    : GameNotification;

public sealed record BidAccepted(string UserId, string DisplayName, long Amount, DateTimeOffset EndsAt, bool Extended)
    : GameNotification;

public sealed record BidRejected(string UserId, string DisplayName, long Amount, BidRejection Reason)
    : GameNotification;

public sealed record GiftReceived(string UserId, string DisplayName, string GiftName, int Count)
    : GameNotification;

public sealed record Winner(string UserId, string DisplayName, long Amount);

public sealed record AuctionEnded(string ItemId, string ItemName, Winner? Winner) : GameNotification;
