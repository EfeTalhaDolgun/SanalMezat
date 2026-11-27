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
        _progression = new Progression(auctions.Ledger, _economy);
    }

    private readonly Progression _progression;

    // Per-round state (team battles) and the optional viewer poll.
    private AuctionMode _currentMode = AuctionMode.Normal;
    private readonly Dictionary<string, Team> _teams = new();
    private readonly HashSet<string> _roundBidders = new();
    private Poll? _poll;
    private DateTimeOffset? _pausedAt;

    public AuctionHouse Auctions { get; }

    public bool IsPollOpen => _poll is not null;

    public AuctionMode CurrentMode => _currentMode;

    public (int Red, int Blue) TeamSizes =>
        (_teams.Count(t => t.Value == Team.Red), _teams.Count(t => t.Value == Team.Blue));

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
        _currentMode = mode;
        _teams.Clear();
        _roundBidders.Clear();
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
        var notes = new List<GameNotification>();
        if (_poll is { } poll && !IsPaused && now >= poll.EndsAt)
        {
            var (winnerItem, votes) = poll.Result();
            _poll = null;
            notes.Add(new PollClosed(winnerItem, votes));
        }

        AuctionOutcome? outcome = null;
        var rewards = new List<GameNotification>();
        var wasRunning = Auctions.Current is { Status: AuctionStatus.Running };
        // Charging the winner, handing over the item and paying rewards happen together or not at all.
        try
        {
            Store.InTransaction(() =>
            {
                outcome = Auctions.Tick(now);
                if (outcome?.WinningBid is { } win)
                {
                    Store.AddOwnedItem(new OwnedItem(win.UserId, _currentItem!, win.Amount, now));
                    rewards.AddRange(_progression.OnWin(win.UserId, DisplayNameOf(win.UserId), outcome.ItemId, now));
                }
                if (outcome is not null && _currentMode == AuctionMode.Team)
                    rewards.Add(SettleTeamBattle(outcome.WinningBid));
            });
        }
        catch (Exception e) when (wasRunning && Auctions.Current is { Status: not AuctionStatus.Running })
        {
            // The round is over but its result could not be stored (rolled back). Void it rather than
            // leave the game waiting forever for an end that was never reported.
            notes.Add(new AuctionVoided(_currentItem!, e.Message));
            return notes;
        }
        if (outcome is null)
            return notes;

        var winner = outcome.WinningBid is { } bid
            ? new Winner(bid.UserId, DisplayNameOf(bid.UserId), bid.Amount)
            : null;
        notes.Add(new AuctionEnded(_currentItem!, winner));
        notes.AddRange(rewards);
        return notes;
    }

    /// <summary>
    /// The auction winner's team wins. Every member of that team who placed an accepted bid this
    /// round gets the same free bonus; the other team loses nothing (no wagers, no deductions).
    /// </summary>
    private TeamBattleEnded SettleTeamBattle(Bid? winningBid)
    {
        var bonus = _economy.TeamBattleBonus;
        if (winningBid is null || !_teams.TryGetValue(winningBid.UserId, out var team))
            return new TeamBattleEnded(null, bonus, 0);

        var rewarded = _roundBidders.Where(u => _teams.TryGetValue(u, out var t) && t == team).ToList();
        if (bonus > 0)
        {
            foreach (var player in rewarded)
                Ledger.Credit(player, bonus);
        }
        return new TeamBattleEnded(team, bonus, rewarded.Count);
    }

    /// <summary>Lets viewers vote for the next item. Only one poll at a time.</summary>
    public IReadOnlyList<GameNotification> OpenPoll(IReadOnlyList<AuctionItem> options, DateTimeOffset now, TimeSpan duration)
    {
        if (_poll is not null)
            return [];
        _poll = new Poll(options, now + duration);
        // Every option is shown on stream, so none of these names may ever come back.
        Store.InTransaction(() =>
        {
            foreach (var option in options)
                Store.MarkItemNameUsed(option.Name);
        });
        return [new PollOpened(options, _poll.EndsAt)];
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
        _pausedAt = now;
        Auctions.Current?.Pause(now);
        return [new GamePaused()];
    }

    public IReadOnlyList<GameNotification> Resume(DateTimeOffset now)
    {
        if (!IsPaused)
            return [];
        IsPaused = false;
        if (_pausedAt is { } pausedAt)
            _poll?.Extend(now - pausedAt);
        _pausedAt = null;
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

    public const string UserIdPrefix = "id:";

    /// <summary>
    /// Deletes everything stored about a player. Input is a display name (must match exactly one
    /// player; names are not unique), or an explicit user id written as "id:&lt;userId&gt;".
    /// The two are never mixed, so a viewer can't pick a name that equals someone else's id.
    /// </summary>
    public IReadOnlyList<GameNotification> DeletePlayerData(string input)
    {
        string userId;
        if (input.StartsWith(UserIdPrefix, StringComparison.OrdinalIgnoreCase))
        {
            userId = input[UserIdPrefix.Length..].Trim();
            if (!Store.PlayerExists(userId))
                return [new PlayerNotFound(input)];
        }
        else
        {
            var matches = Store.FindUserIdsByDisplayName(input);
            if (matches.Count == 0)
                return [new PlayerNotFound(input)];
            if (matches.Count > 1)
                return [new PlayerNameAmbiguous(input, matches)];
            userId = matches[0];
        }

        var displayName = _displayNames.GetValueOrDefault(userId, input);
        if (Auctions.Current is { Status: AuctionStatus.Running, HighestBid: { } lead } && lead.UserId == userId)
            return [new PlayerDeletionBlocked(displayName)];

        Store.DeletePlayer(userId);
        Forget(userId);
        return [new PlayerDataDeleted(displayName)];
    }

    /// <summary>
    /// Removes every player created by the test tools ("test:" ids), e.g. right before going live.
    /// Waits if a test player leads the running round, like <see cref="DeletePlayerData"/>.
    /// </summary>
    public IReadOnlyList<GameNotification> DeleteTestData()
    {
        if (Auctions.Current is { Status: AuctionStatus.Running, HighestBid: { } lead } && TestPlayers.IsTest(lead.UserId))
            return [new PlayerDeletionBlocked(DisplayNameOf(lead.UserId))];

        var ids = Store.FindUserIdsWithPrefix(TestPlayers.Prefix)
            .Concat(_players).Concat(_roundBidders).Concat(_teams.Keys)
            .Where(TestPlayers.IsTest)
            .ToHashSet();
        var stored = 0;
        Store.InTransaction(() =>
        {
            foreach (var userId in ids)
            {
                if (Store.DeletePlayer(userId))
                    stored++;
            }
        });
        foreach (var userId in ids)
            Forget(userId);
        return [new TestDataDeleted(stored)];
    }

    /// <summary>Forgets every in-memory reference, so no later payout (bonus, team win) recreates the row.</summary>
    private void Forget(string userId)
    {
        _players.Remove(userId);
        _displayNames.Remove(userId);
        _roundBidders.Remove(userId);
        _teams.Remove(userId);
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
            case "!gorevler":
                return [new QuestStatusShown(userId, name, _progression.StatusFor(userId, now))];
            case "!kirmizi":
                return JoinTeam(userId, name, Team.Red);
            case "!mavi":
                return JoinTeam(userId, name, Team.Blue);
            case var command when command.StartsWith("!oy"):
                if (_poll is not null && int.TryParse(command.AsSpan(3).Trim(), out var choice))
                    _poll.Vote(userId, choice - 1); // free and silent; nothing is stored
                return [];
        }

        if (!BidCommandParser.TryParse(text, out var amount))
            return [];

        // The daily bonus counts towards this bid's affordability, but nothing is written
        // until the bid is accepted: a rejected bid leaves no trace in the store.
        var today = _economy.DayOf(now);
        var bonus = _economy.DailyBonus > 0 && Store.GetLastDailyBonus(userId) != today ? _economy.DailyBonus : 0;

        var endsBefore = Auctions.Current?.EndsAt;
        var result = Auctions.PlaceBid(userId, amount, now, pendingCredit: bonus);
        if (result != BidRejection.None)
            return [new BidRejected(userId, name, amount, result)];

        _players.Add(userId); // only accepted bids count as playing (bonus eligibility)
        _roundBidders.Add(userId);
        var rewards = new List<GameNotification>();
        Store.InTransaction(() =>
        {
            Store.SetDisplayName(userId, name);
            if (bonus > 0)
            {
                Ledger.Credit(userId, bonus);
                Store.SetLastDailyBonus(userId, today);
            }
            rewards.AddRange(_progression.OnBidAccepted(userId, name, Auctions.Current!.ItemId, now));
        });

        var notes = new List<GameNotification>(3);
        if (bonus > 0)
            notes.Add(new DailyBonusGranted(userId, name, bonus));
        var endsAt = Auctions.Current!.EndsAt;
        notes.Add(new BidAccepted(userId, name, amount, endsAt, endsAt != endsBefore));
        notes.AddRange(rewards);
        return notes;
    }

    private IReadOnlyList<GameNotification> JoinTeam(string userId, string name, Team team)
    {
        var teamRoundRunning = _currentMode == AuctionMode.Team
                               && Auctions.Current is { Status: AuctionStatus.Running };
        if (!teamRoundRunning || !_teams.TryAdd(userId, team))
            return []; // outside team rounds, or already in a team this round
        return [new TeamJoined(userId, name, team)];
    }

    /// <summary>"!GÖREVLER", "!görevler" and "!gorevler" are the same command.</summary>
    private static string NormalizeCommand(string text) =>
        text.Trim().ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))
            .Replace('ı', 'i').Replace('ö', 'o').Replace('ü', 'u').Replace('ş', 's').Replace('ç', 'c').Replace('ğ', 'g');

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
