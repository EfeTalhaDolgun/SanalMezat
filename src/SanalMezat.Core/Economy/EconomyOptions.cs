namespace SanalMezat.Core.Economy;

/// <summary>Free Altın sources. Nothing here is tied to likes, follows, shares, chat or gifts.</summary>
public sealed record EconomyOptions(long DailyBonus = 200, long TeamBattleBonus = 50)
{
    /// <summary>Offset used to decide "today" for the daily bonus (Türkiye, UTC+3, no DST).</summary>
    public TimeSpan DayOffset { get; init; } = TimeSpan.FromHours(3);

    public DateOnly DayOf(DateTimeOffset moment) => DateOnly.FromDateTime(moment.ToOffset(DayOffset).DateTime);
}
