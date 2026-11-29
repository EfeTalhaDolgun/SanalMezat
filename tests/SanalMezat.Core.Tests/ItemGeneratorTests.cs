using SanalMezat.Core.Items;

namespace SanalMezat.Core.Tests;

public class ItemGeneratorTests
{
    [Fact]
    public void Same_seed_generates_same_items()
    {
        var a = new ItemGenerator(seed: 42);
        var b = new ItemGenerator(seed: 42);

        for (var i = 0; i < 30; i++)
            Assert.Equal(a.Next(), b.Next());
    }

    [Fact]
    public void Every_item_comes_from_the_catalog()
    {
        var generator = new ItemGenerator(seed: 3);
        var catalog = ItemCatalog.All.ToDictionary(i => i.Key);

        Assert.All(Enumerable.Range(0, 500).Select(_ => generator.Next()), item =>
        {
            var entry = catalog[item.IconKey];
            Assert.Equal(entry.Name, item.Name);
            Assert.Equal(entry.Rarity, item.Rarity);
            Assert.Equal(entry.Story, item.Story);
        });
    }

    [Fact]
    public void Ids_are_unique_even_when_items_repeat()
    {
        var generator = new ItemGenerator(seed: 3);
        var items = Enumerable.Range(0, 1500).Select(_ => generator.Next()).ToList();

        Assert.Equal(items.Count, items.Select(i => i.Id).Distinct().Count());
    }

    [Theory]
    [InlineData(20)]
    [InlineData(5)]
    public void Recent_items_do_not_come_back_too_soon(int window)
    {
        var generator = new ItemGenerator(seed: 21, noRepeatWindow: window);
        var keys = Enumerable.Range(0, 3000).Select(_ => generator.Next().IconKey).ToList();
        var poolSize = ItemCatalog.All.GroupBy(i => i.Rarity).ToDictionary(g => g.Key, g => g.Count());
        var rarity = ItemCatalog.All.ToDictionary(i => i.Key, i => i.Rarity);

        var lastSeen = new Dictionary<string, int>();
        for (var i = 0; i < keys.Count; i++)
        {
            if (lastSeen.TryGetValue(keys[i], out var previous))
            {
                // Away for more than the window, or its whole (small) pool was used in between.
                var minimumGap = Math.Min(window + 1, poolSize[rarity[keys[i]]]);
                Assert.True(i - previous >= minimumGap, $"{keys[i]} came back after {i - previous} picks");
            }
            lastSeen[keys[i]] = i;
        }
    }

    [Fact]
    public void Every_catalog_item_eventually_appears()
    {
        var generator = new ItemGenerator(seed: 8);
        var seen = Enumerable.Range(0, 5000).Select(_ => generator.Next().IconKey).ToHashSet();

        Assert.Equal(ItemCatalog.All.Count, seen.Count);
    }

    [Fact]
    public void A_poll_gets_three_different_items()
    {
        var generator = new ItemGenerator(seed: 13);
        for (var round = 0; round < 200; round++)
        {
            var options = new[] { generator.Next(), generator.Next(), generator.Next() };
            Assert.Equal(3, options.Select(o => o.Name).Distinct().Count());
        }
    }

    [Fact]
    public void Every_item_is_fully_described_before_bidding()
    {
        var generator = new ItemGenerator(seed: 5);

        Assert.All(Enumerable.Range(0, 200).Select(_ => generator.Next()), item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Name));
            Assert.False(string.IsNullOrWhiteSpace(item.Story));
            Assert.False(string.IsNullOrWhiteSpace(item.IconKey));
            Assert.Equal(RarityTable.StartingPrice(item.Rarity), item.StartingPrice);
            Assert.Equal(RarityTable.Duration(item.Rarity), item.Duration);
        });
    }

    [Fact]
    public void All_rarities_appear_and_legendary_is_rarest()
    {
        var generator = new ItemGenerator(seed: 11);
        var counts = Enumerable.Range(0, 2000)
            .Select(_ => generator.Next().Rarity)
            .GroupBy(r => r)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(Enum.GetValues<Rarity>().Length, counts.Count);
        Assert.True(counts[Rarity.Legendary] < counts[Rarity.Epic]);
        Assert.True(counts[Rarity.Epic] < counts[Rarity.Rare]);
        Assert.True(counts[Rarity.Rare] < counts[Rarity.Common]);
    }

    [Fact]
    public void Rarer_items_start_higher_and_last_longer()
    {
        var rarities = Enum.GetValues<Rarity>();
        for (var i = 1; i < rarities.Length; i++)
        {
            Assert.True(RarityTable.StartingPrice(rarities[i]) > RarityTable.StartingPrice(rarities[i - 1]));
            Assert.True(RarityTable.Duration(rarities[i]) >= RarityTable.Duration(rarities[i - 1]));
        }
    }
}
