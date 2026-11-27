using SanalMezat.Core.Items;

namespace SanalMezat.Core.Storage;

/// <summary>Non-persistent store for tests and quick runs. Transactions are not rolled back.</summary>
public sealed class InMemoryGameStore : IGameStore
{
    private sealed class Player
    {
        public long? Balance;
        public string? DisplayName;
        public DateOnly? LastDailyBonus;
    }

    private readonly Dictionary<string, Player> _players = new();
    private readonly List<OwnedItem> _items = new();
    private readonly Dictionary<string, string> _usedNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<(string UserId, string Scope, string Key)> _progress = new();

    public bool AddProgressKey(string userId, string scope, string key) => _progress.Add((userId, scope, key));

    public int CountProgressKeys(string userId, string scope) =>
        _progress.Count(p => p.UserId == userId && p.Scope == scope);

    public bool HasProgressKey(string userId, string scope, string key) => _progress.Contains((userId, scope, key));

    public long? GetBalance(string userId) => _players.GetValueOrDefault(userId)?.Balance;

    public void SetBalance(string userId, long balance) => PlayerFor(userId).Balance = balance;

    public void SetDisplayName(string userId, string displayName) => PlayerFor(userId).DisplayName = displayName;

    public IReadOnlyList<string> FindUserIdsByDisplayName(string displayName) =>
        _players.Where(p => string.Equals(p.Value.DisplayName, displayName, StringComparison.OrdinalIgnoreCase))
            .Select(p => p.Key)
            .ToList();

    public bool PlayerExists(string userId) => _players.ContainsKey(userId) || _items.Any(i => i.UserId == userId);

    public IReadOnlyList<string> FindUserIdsWithPrefix(string prefix) =>
        _players.Keys.Concat(_items.Select(i => i.UserId)).Concat(_progress.Select(p => p.UserId))
            .Where(id => id.StartsWith(prefix, StringComparison.Ordinal))
            .Distinct()
            .ToList();

    public DateOnly? GetLastDailyBonus(string userId) => _players.GetValueOrDefault(userId)?.LastDailyBonus;

    public void SetLastDailyBonus(string userId, DateOnly day) => PlayerFor(userId).LastDailyBonus = day;

    public void AddOwnedItem(OwnedItem item)
    {
        PlayerFor(item.UserId);
        _items.Add(item);
    }

    public IReadOnlyList<OwnedItem> GetInventory(string userId) => _items.Where(i => i.UserId == userId).ToList();

    public IReadOnlyList<CollectorRank> GetTopCollectors(int count) =>
        _items.GroupBy(i => i.UserId)
            .Select(g => new CollectorRank(g.Key, _players[g.Key].DisplayName ?? g.Key,
                g.Count(), g.Count(i => i.Item.Rarity == Rarity.Legendary)))
            .OrderByDescending(r => r.ItemCount)
            .ThenByDescending(r => r.LegendaryCount)
            .ThenBy(r => r.UserId, StringComparer.Ordinal)
            .Take(count)
            .ToList();

    public IReadOnlyCollection<string> GetUsedItemNames() => _usedNames.Values.ToList();

    public void MarkItemNameUsed(string name) => _usedNames.TryAdd(name, name);

    public bool DeletePlayer(string userId)
    {
        var removed = _items.RemoveAll(i => i.UserId == userId);
        removed += _progress.RemoveWhere(p => p.UserId == userId);
        return _players.Remove(userId) || removed > 0;
    }

    public void InTransaction(Action action) => action();

    private Player PlayerFor(string userId)
    {
        if (!_players.TryGetValue(userId, out var player))
            _players[userId] = player = new Player();
        return player;
    }
}
