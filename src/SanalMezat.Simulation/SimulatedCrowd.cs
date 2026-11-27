using SanalMezat.Core.Game;
using SanalMezat.Core.Live;

namespace SanalMezat.Simulation;

/// <summary>Deterministic fake viewers for developing without a live stream.</summary>
public sealed class SimulatedCrowd
{
    private static readonly string[] Names =
    [
        "kartal34", "mavi_bulut", "gece_kusu", "cayci_hasan", "pixel_ayse",
        "ruzgar", "kedi_sever", "zeytin", "yildiz_tozu", "efsane_mert",
    ];

    private static readonly string[] Gifts = ["Rose", "Heart", "Star", "Crown"];

    private static readonly string[] ChatLines =
    [
        "selam herkese", "bu eşya çok iyi", "kim alacak bunu?", "hadi hadi!", "son saniye!",
    ];

    private readonly Random _random;
    private long _counter;

    public SimulatedCrowd(int seed) => _random = new Random(seed);

    public LiveEvent Next(long minimumNextBid)
    {
        var name = Names[_random.Next(Names.Length)];
        var id = $"sim-{_counter++}";
        var userId = TestPlayers.IdFor(name);
        var roll = _random.Next(100);

        if (roll < 75)
        {
            // Mostly bid at the minimum, sometimes jump ahead in steps of 50.
            var amount = minimumNextBid + 50L * _random.Next(0, 4);
            return new ChatMessageEvent(id, userId, name, $"!{amount}");
        }

        if (roll < 92)
            return new ChatMessageEvent(id, userId, name, ChatLines[_random.Next(ChatLines.Length)]);

        return new GiftEvent(id, userId, name, Gifts[_random.Next(Gifts.Length)], _random.Next(1, 6));
    }
}
