namespace SanalMezat.Core.Game;

/// <summary>Round types the host can start. None of them add chance; they only change price/time.</summary>
public enum AuctionMode { Normal, Flash, Boss, Surprise, Team }

public static class AuctionModes
{
    public static (long StartingPrice, TimeSpan Duration) Shape(AuctionMode mode, long price, TimeSpan duration) =>
        mode switch
        {
            AuctionMode.Flash => (price, TimeSpan.FromSeconds(15)),
            AuctionMode.Boss => (price * 2, TimeSpan.FromSeconds(90)),
            _ => (price, duration), // Normal, Surprise (host-started, item still previewed), Team
        };

    public static string DisplayName(AuctionMode mode) => mode switch
    {
        AuctionMode.Flash => "Flash Mezat",
        AuctionMode.Boss => "Boss Mezatı",
        AuctionMode.Surprise => "Sürpriz Mezat",
        AuctionMode.Team => "Takım Savaşı",
        _ => "Mezat",
    };
}

/// <summary>Teams for a team-battle round. Joining is free; losing costs nothing.</summary>
public enum Team { Red, Blue }

public static class TeamNames
{
    public static string Of(Team team) => team == Team.Red ? "Kırmızı Takım" : "Mavi Takım";
}
