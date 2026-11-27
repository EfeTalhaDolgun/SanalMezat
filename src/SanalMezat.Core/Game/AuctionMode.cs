namespace SanalMezat.Core.Game;

/// <summary>Round types the host can start. None of them add chance; they only change price/time.</summary>
public enum AuctionMode { Normal, Flash, Boss, Surprise }

public static class AuctionModes
{
    public static (long StartingPrice, TimeSpan Duration) Shape(AuctionMode mode, long price, TimeSpan duration) =>
        mode switch
        {
            AuctionMode.Flash => (price, TimeSpan.FromSeconds(15)),
            AuctionMode.Boss => (price * 2, TimeSpan.FromSeconds(90)),
            _ => (price, duration), // Normal, Surprise (surprise = host-started, item still previewed)
        };

    public static string DisplayName(AuctionMode mode) => mode switch
    {
        AuctionMode.Flash => "Flash Mezat",
        AuctionMode.Boss => "Boss Mezatı",
        AuctionMode.Surprise => "Sürpriz Mezat",
        _ => "Mezat",
    };
}
