using SanalMezat.Core.Auctions;
using SanalMezat.Core.Items;

namespace SanalMezat.Core.Game;

/// <summary>Things that happened in the game, for the UI / announcer to present.</summary>
public abstract record GameNotification;

public sealed record AuctionStarted(AuctionItem Item, DateTimeOffset EndsAt, AuctionMode Mode = AuctionMode.Normal)
    : GameNotification;

public sealed record BidAccepted(string UserId, string DisplayName, long Amount, DateTimeOffset EndsAt, bool Extended)
    : GameNotification;

public sealed record BidRejected(string UserId, string DisplayName, long Amount, BidRejection Reason)
    : GameNotification;

public sealed record GiftReceived(string UserId, string DisplayName, string GiftName, int Count)
    : GameNotification;

public sealed record Winner(string UserId, string DisplayName, long Amount);

public sealed record AuctionEnded(AuctionItem Item, Winner? Winner) : GameNotification;

// Host-initiated (shown on screen with the host's signature)
public sealed record HostAnnouncement(string Text) : GameNotification;

public sealed record GamePaused : GameNotification;

public sealed record GameResumed(DateTimeOffset? EndsAt) : GameNotification;

public sealed record AuctionCancelled(AuctionItem Item) : GameNotification;

/// <summary>Storing the round's result failed; everything was rolled back and nobody paid or won.</summary>
public sealed record AuctionVoided(AuctionItem Item, string Reason) : GameNotification;

public sealed record BonusGranted(long Amount, int PlayerCount) : GameNotification;

public sealed record PlayerDataDeleted(string DisplayName) : GameNotification;

/// <summary>The player leads the running round; delete after it ends so the win isn't re-recorded.</summary>
public sealed record PlayerDeletionBlocked(string DisplayName) : GameNotification;

/// <summary>Every "test:" player was removed (count may be 0).</summary>
public sealed record TestDataDeleted(int PlayerCount) : GameNotification;

public sealed record PlayerNotFound(string DisplayName) : GameNotification;

/// <summary>Several players share this name; the host must delete by one of these user ids.</summary>
public sealed record PlayerNameAmbiguous(string DisplayName, IReadOnlyList<string> UserIds) : GameNotification;

// Economy / viewer commands
public sealed record DailyBonusGranted(string UserId, string DisplayName, long Amount) : GameNotification;

public sealed record BalanceShown(string UserId, string DisplayName, long Balance) : GameNotification;

// Team battle: joining is free, the losing team loses nothing.
public sealed record TeamJoined(string UserId, string DisplayName, Team Team) : GameNotification;

public sealed record TeamBattleEnded(Team? WinningTeam, long BonusPerPlayer, int RewardedPlayers) : GameNotification;

// Viewer poll for the next item.
public sealed record PollOpened(IReadOnlyList<AuctionItem> Options, DateTimeOffset EndsAt) : GameNotification;

public sealed record PollClosed(AuctionItem Winner, IReadOnlyList<int> Votes) : GameNotification;

// Free Altın from playing (never from likes, follows, chat or gifts)
public sealed record QuestCompleted(string UserId, string DisplayName, string QuestTitle, long Reward) : GameNotification;

public sealed record AchievementUnlocked(string UserId, string DisplayName, string Title, long Reward) : GameNotification;

public sealed record QuestStatus(string Title, int Progress, int Target, long Reward);

public sealed record QuestStatusShown(string UserId, string DisplayName, IReadOnlyList<QuestStatus> Quests) : GameNotification;

public sealed record InventoryShown(string UserId, string DisplayName, int ItemCount, int LegendaryCount,
    IReadOnlyList<string> RecentItems) : GameNotification;
