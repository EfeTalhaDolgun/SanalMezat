using SanalMezat.Core.Items;

namespace SanalMezat.Core.Storage;

public sealed record OwnedItem(string UserId, AuctionItem Item, long Price, DateTimeOffset WonAt);

public sealed record CollectorRank(string UserId, string DisplayName, int ItemCount, int LegendaryCount);

/// <summary>
/// Persistence boundary for GameCore. Only data the game needs is stored:
/// players who placed an accepted bid (name, Altın, daily bonus date) and their items.
/// Implementations are used from a single thread.
/// </summary>
public interface IGameStore
{
    long? GetBalance(string userId);
    void SetBalance(string userId, long balance);

    void SetDisplayName(string userId, string displayName);

    /// <summary>Display names are not unique, so every matching user id is returned.</summary>
    IReadOnlyList<string> FindUserIdsByDisplayName(string displayName);

    bool PlayerExists(string userId);

    DateOnly? GetLastDailyBonus(string userId);
    void SetLastDailyBonus(string userId, DateOnly day);

    void AddOwnedItem(OwnedItem item);
    IReadOnlyList<OwnedItem> GetInventory(string userId);
    IReadOnlyList<CollectorRank> GetTopCollectors(int count);

    IReadOnlyCollection<string> GetUsedItemNames();
    void MarkItemNameUsed(string name);

    /// <summary>Removes everything stored about a player. Returns false if nothing was stored.</summary>
    bool DeletePlayer(string userId);

    /// <summary>Runs the action atomically (all changes or none, where the store supports it).</summary>
    void InTransaction(Action action);
}
