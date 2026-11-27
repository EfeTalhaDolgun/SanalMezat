namespace SanalMezat.Core.Economy;

/// <summary>
/// Free in-game Altın balances. Altın cannot be bought, cashed out or transferred between players.
/// </summary>
public sealed class GoldLedger
{
    private readonly long _startingBalance;
    private readonly Dictionary<string, long> _balances = new();

    public GoldLedger(long startingBalance)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(startingBalance);
        _startingBalance = startingBalance;
    }

    public long GetBalance(string userId) =>
        _balances.TryGetValue(userId, out var balance) ? balance : _startingBalance;

    /// <summary>Adds free Altın (bonuses, quests). Never called in response to gifts.</summary>
    public void Credit(string userId, long amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        _balances[userId] = GetBalance(userId) + amount;
    }

    public bool TryDebit(string userId, long amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        var balance = GetBalance(userId);
        if (balance < amount)
            return false;

        _balances[userId] = balance - amount;
        return true;
    }
}
