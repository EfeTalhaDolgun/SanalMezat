using System.Globalization;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Items;
using SanalMezat.Core.Storage;

namespace SanalMezat.Core.Game;

public sealed record QuestDefinition(string Id, string Title, int Target, long Reward);

public sealed record AchievementDefinition(string Id, string Title, long Reward,
    Func<IReadOnlyList<OwnedItem>, bool> IsMet);

/// <summary>
/// Daily quests and one-time collection achievements: free Altın earned only by playing
/// (accepted bids and wins). Progress is stored as unique keys, so every reward is paid once.
/// </summary>
public sealed class Progression
{
    public static readonly QuestDefinition JoinAuctions = new("join3", "3 farklı mezata teklif ver", 3, 100);
    public static readonly QuestDefinition WinAuction = new("win1", "Bir mezat kazan", 1, 150);
    public static readonly IReadOnlyList<QuestDefinition> DailyQuests = [JoinAuctions, WinAuction];

    public static readonly IReadOnlyList<AchievementDefinition> Achievements =
    [
        new("first-item", "İlk Eşya", 100, items => items.Count >= 1),
        new("collector-5", "Koleksiyoncu", 250, items => items.Count >= 5),
        new("collector-10", "Büyük Koleksiyoncu", 500, items => items.Count >= 10),
        new("legendary", "Efsane Avcısı", 300, items => items.Any(i => i.Item.Rarity == Rarity.Legendary)),
        new("rainbow", "Gökkuşağı Koleksiyonu", 300,
            items => Enum.GetValues<Rarity>().All(r => items.Any(i => i.Item.Rarity == r))),
    ];

    private const string AchievementScope = "ach";

    private readonly IGameStore _store;
    private readonly GoldLedger _ledger;
    private readonly EconomyOptions _economy;

    public Progression(GoldLedger ledger, EconomyOptions economy)
    {
        _ledger = ledger;
        _store = ledger.Store;
        _economy = economy;
    }

    public IEnumerable<GameNotification> OnBidAccepted(string userId, string name, string auctionId, DateTimeOffset now) =>
        Advance(JoinAuctions, userId, name, auctionId, now);

    public IEnumerable<GameNotification> OnWin(string userId, string name, string auctionId, DateTimeOffset now)
    {
        var notes = Advance(WinAuction, userId, name, auctionId, now).ToList();

        var items = _store.GetInventory(userId);
        foreach (var achievement in Achievements)
        {
            if (!achievement.IsMet(items) || !_store.AddProgressKey(userId, AchievementScope, achievement.Id))
                continue;
            _ledger.Credit(userId, achievement.Reward);
            notes.Add(new AchievementUnlocked(userId, name, achievement.Title, achievement.Reward));
        }
        return notes;
    }

    public IReadOnlyList<QuestStatus> StatusFor(string userId, DateTimeOffset now) =>
        DailyQuests
            .Select(q => new QuestStatus(q.Title,
                Math.Min(q.Target, _store.CountProgressKeys(userId, Scope(q, now))), q.Target, q.Reward))
            .ToList();

    private IEnumerable<GameNotification> Advance(QuestDefinition quest, string userId, string name,
        string auctionId, DateTimeOffset now)
    {
        var scope = Scope(quest, now);
        // Reward exactly when the target is reached; keys are never removed, so this fires once a day.
        if (!_store.AddProgressKey(userId, scope, auctionId) || _store.CountProgressKeys(userId, scope) != quest.Target)
            yield break;

        _ledger.Credit(userId, quest.Reward);
        yield return new QuestCompleted(userId, name, quest.Title, quest.Reward);
    }

    private string Scope(QuestDefinition quest, DateTimeOffset now) =>
        $"q:{_economy.DayOf(now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}:{quest.Id}";
}
