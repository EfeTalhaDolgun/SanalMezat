using SanalMezat.Core.Commands;
using SanalMezat.Core.Game;
using SanalMezat.Core.Live;
using SanalMezat.Simulation;

namespace SanalMezat.Core.Tests;

public class SimulatedCrowdTests
{
    [Fact]
    public void Same_seed_produces_same_events()
    {
        var a = new SimulatedCrowd(seed: 42);
        var b = new SimulatedCrowd(seed: 42);

        for (var i = 0; i < 50; i++)
            Assert.Equal(a.Next(minimumNextBid: 100), b.Next(minimumNextBid: 100));
    }

    [Fact]
    public void Generated_bids_are_valid_commands_at_or_above_minimum()
    {
        var crowd = new SimulatedCrowd(seed: 7);

        var bids = Enumerable.Range(0, 500)
            .Select(_ => crowd.Next(minimumNextBid: 250))
            .OfType<ChatMessageEvent>()
            .Where(e => e.Text.StartsWith('!'))
            .ToList();

        Assert.NotEmpty(bids);
        Assert.All(bids, e =>
        {
            Assert.True(BidCommandParser.TryParse(e.Text, out var amount));
            Assert.True(amount >= 250);
        });
    }

    [Fact]
    public void Produces_a_mix_of_bids_chat_and_gifts_with_unique_ids()
    {
        var crowd = new SimulatedCrowd(seed: 1);
        var events = Enumerable.Range(0, 500).Select(_ => crowd.Next(100)).ToList();

        Assert.Contains(events, e => e is GiftEvent);
        Assert.Contains(events, e => e is ChatMessageEvent c && !c.Text.StartsWith('!'));
        Assert.Equal(events.Count, events.Select(e => e.EventId).Distinct().Count());
    }

    [Fact]
    public void Simulated_viewers_are_test_players_shown_without_the_prefix()
    {
        var crowd = new SimulatedCrowd(seed: 3);
        var events = Enumerable.Range(0, 100).Select(_ => crowd.Next(100)).ToList();

        Assert.All(events, e =>
        {
            Assert.True(TestPlayers.IsTest(e.UserId), e.UserId);
            Assert.Equal(TestPlayers.Prefix + e.DisplayName, e.UserId);
        });
    }
}
