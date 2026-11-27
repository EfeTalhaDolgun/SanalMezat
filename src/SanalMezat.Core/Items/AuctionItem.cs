namespace SanalMezat.Core.Items;

public enum Rarity { Common, Rare, Epic, Legendary }

/// <summary>
/// A purely virtual, original collectible. Everything about it is known and shown
/// before bidding opens; it has no monetary value.
/// </summary>
public sealed record AuctionItem(
    string Id,
    string Name,
    Rarity Rarity,
    string Story,
    string IconKey,
    long StartingPrice,
    TimeSpan Duration);

/// <summary>Rarity only shapes the auction (price/duration); it never introduces chance for players.</summary>
public static class RarityTable
{
    public static long StartingPrice(Rarity rarity) => rarity switch
    {
        Rarity.Common => 100,
        Rarity.Rare => 200,
        Rarity.Epic => 350,
        Rarity.Legendary => 600,
        _ => throw new ArgumentOutOfRangeException(nameof(rarity)),
    };

    public static TimeSpan Duration(Rarity rarity) => rarity switch
    {
        Rarity.Common => TimeSpan.FromSeconds(30),
        Rarity.Rare => TimeSpan.FromSeconds(40),
        Rarity.Epic => TimeSpan.FromSeconds(50),
        Rarity.Legendary => TimeSpan.FromSeconds(60),
        _ => throw new ArgumentOutOfRangeException(nameof(rarity)),
    };

    /// <summary>How often each rarity is generated (relative weights).</summary>
    public static int Weight(Rarity rarity) => rarity switch
    {
        Rarity.Common => 55,
        Rarity.Rare => 28,
        Rarity.Epic => 13,
        Rarity.Legendary => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(rarity)),
    };

    public static string DisplayName(Rarity rarity) => rarity switch
    {
        Rarity.Common => "Sıradan",
        Rarity.Rare => "Nadir",
        Rarity.Epic => "Destansı",
        Rarity.Legendary => "Efsanevi",
        _ => throw new ArgumentOutOfRangeException(nameof(rarity)),
    };
}
