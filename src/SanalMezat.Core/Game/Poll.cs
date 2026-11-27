using SanalMezat.Core.Items;

namespace SanalMezat.Core.Game;

/// <summary>
/// Viewers pick the next item. One free vote per viewer (last vote counts). The most votes
/// win; ties go to the earlier option, so the result never depends on chance. Votes are not stored.
/// </summary>
public sealed class Poll
{
    private readonly Dictionary<string, int> _votes = new();

    public Poll(IReadOnlyList<AuctionItem> options, DateTimeOffset endsAt)
    {
        if (options.Count < 2)
            throw new ArgumentException("A poll needs at least two options.", nameof(options));
        Options = options;
        EndsAt = endsAt;
    }

    public IReadOnlyList<AuctionItem> Options { get; }
    public DateTimeOffset EndsAt { get; private set; }

    /// <param name="optionIndex">Zero-based option index; invalid indexes are ignored.</param>
    public void Vote(string userId, int optionIndex)
    {
        if (optionIndex >= 0 && optionIndex < Options.Count)
            _votes[userId] = optionIndex;
    }

    public void Extend(TimeSpan by) => EndsAt += by;

    public (AuctionItem Winner, IReadOnlyList<int> Votes) Result()
    {
        var counts = new int[Options.Count];
        foreach (var vote in _votes.Values)
            counts[vote]++;

        var best = 0;
        for (var i = 1; i < counts.Length; i++)
        {
            if (counts[i] > counts[best])
                best = i;
        }
        return (Options[best], counts);
    }
}
