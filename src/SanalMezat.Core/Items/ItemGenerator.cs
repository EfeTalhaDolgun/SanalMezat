namespace SanalMezat.Core.Items;

/// <summary>
/// Picks the next item from the fixed <see cref="ItemCatalog"/>. Rarity is rolled with
/// <see cref="RarityTable.Weight"/>, then an item of that rarity is chosen that has not been shown
/// recently. Deterministic for a given seed.
/// </summary>
public sealed class ItemGenerator
{
    /// <summary>How many recent items are kept out of the next picks (per rarity, as far as the pool allows).</summary>
    public const int DefaultNoRepeatWindow = 20;

    private readonly Random _random;
    private readonly IReadOnlyList<CatalogItem> _catalog;
    private readonly int _noRepeatWindow;
    private readonly List<string> _recent = new(); // keys, oldest first

    public ItemGenerator(int seed, int noRepeatWindow = DefaultNoRepeatWindow)
        : this(seed, ItemCatalog.All, noRepeatWindow)
    {
    }

    public ItemGenerator(int seed, IReadOnlyList<CatalogItem> catalog, int noRepeatWindow = DefaultNoRepeatWindow)
    {
        if (catalog.Count == 0)
            throw new ArgumentException("Katalog boş olamaz.", nameof(catalog));
        _random = new Random(seed);
        _catalog = catalog;
        _noRepeatWindow = Math.Max(0, noRepeatWindow);
    }

    public AuctionItem Next()
    {
        var pick = Pick(RollRarity());
        Remember(pick.Key);
        return new AuctionItem(NewId(), pick.Name, pick.Rarity, pick.Story, pick.Key,
            RarityTable.StartingPrice(pick.Rarity), RarityTable.Duration(pick.Rarity));
    }

    private Rarity RollRarity()
    {
        // Only rarities the catalog actually has, so a partial catalog never loops.
        var rarities = Enum.GetValues<Rarity>().Where(r => _catalog.Any(i => i.Rarity == r)).ToArray();
        var roll = _random.Next(rarities.Sum(RarityTable.Weight));
        foreach (var rarity in rarities)
        {
            roll -= RarityTable.Weight(rarity);
            if (roll < 0)
                return rarity;
        }
        return rarities[^1];
    }

    private CatalogItem Pick(Rarity rarity)
    {
        var pool = _catalog.Where(i => i.Rarity == rarity).ToList();
        var fresh = pool.Where(i => !_recent.Contains(i.Key)).ToList();
        if (fresh.Count > 0)
            return fresh[_random.Next(fresh.Count)];

        // Every item of this rarity was shown recently (small pools, e.g. 3 legendaries):
        // take the one shown longest ago.
        return pool.MinBy(i => _recent.LastIndexOf(i.Key))!;
    }

    private void Remember(string key)
    {
        _recent.Remove(key);
        _recent.Add(key);
        while (_recent.Count > _noRepeatWindow)
            _recent.RemoveAt(0);
    }

    private string NewId()
    {
        Span<byte> bytes = stackalloc byte[16];
        _random.NextBytes(bytes);
        return new Guid(bytes).ToString("N");
    }
}
