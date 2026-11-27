using SanalMezat.Core.Storage;

namespace SanalMezat.Core.Economy;

/// <summary>
/// Free in-game Altın balances. Altın cannot be bought, cashed out or transferred between players.
/// New players start with <c>startingBalance</c>; balances live in the <see cref="IGameStore"/>.
/// </summary>
public sealed class GoldLedger
{
    private readonly long _startingBalance;

    public GoldLedger(long startingBalance, IGameStore? store = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startingBalance);
        _startingBalance = startingBalance;
        Store = store ?? new InMemoryGameStore();
    }

    public IGameStore Store { get; }

    public long GetBalance(string userId) => Store.GetBalance(userId) ?? _startingBalance;

    /// <summary>Adds free Altın (bonuses, quests). Never called in response to gifts.</summary>
    public void Credit(string userId, long amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        Store.SetBalance(userId, GetBalance(userId) + amount);
    }

    public bool TryDebit(string userId, long amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        var balance = GetBalance(userId);
        if (balance < amount)
            return false;

        Store.SetBalance(userId, balance - amount);
        return true;
    }
}
