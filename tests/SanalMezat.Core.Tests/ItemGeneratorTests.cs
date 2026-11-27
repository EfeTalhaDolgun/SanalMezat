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
    public void Generated_names_and_ids_are_unique()
    {
        var generator = new ItemGenerator(seed: 3);
        var items = Enumerable.Range(0, 1500).Select(_ => generator.Next()).ToList();

        Assert.Equal(items.Count, items.Select(i => i.Name).Distinct().Count());
        Assert.Equal(items.Count, items.Select(i => i.Id).Distinct().Count());
    }

    [Fact]
    public void Never_repeats_names_that_already_exist()
    {
        var first = new ItemGenerator(seed: 9);
        var existing = Enumerable.Range(0, 200).Select(_ => first.Next().Name).ToHashSet();

        var second = new ItemGenerator(seed: 9, existingNames: existing);
        var fresh = Enumerable.Range(0, 200).Select(_ => second.Next().Name);

        Assert.DoesNotContain(fresh, existing.Contains);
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
