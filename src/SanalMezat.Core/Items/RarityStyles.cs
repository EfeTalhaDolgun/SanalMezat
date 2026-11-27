namespace SanalMezat.Core.Items;

/// <summary>How the item card enters the screen; later values are more dramatic.</summary>
public enum CardIntro { Fade, Slide, Grow, Burst }

/// <param name="Colour">Frame / label colour, "rrggbb".</param>
/// <param name="GlowStrength">0 (none) to 1 (strong) light behind the item.</param>
/// <param name="Rays">Slowly turning light rays behind the item.</param>
/// <param name="Particles">Floating sparkles (0 = none).</param>
/// <param name="Pulse">The rarity label pulses.</param>
public sealed record RarityStyle(string Colour, string Label, int FrameWidth, float GlowStrength,
    bool Rays, int Particles, CardIntro Intro, bool Pulse);

/// <summary>
/// Rarity changes only how an item is presented (and its price/duration, see RarityTable);
/// it never adds chance for players.
/// </summary>
public static class RarityStyles
{
    public static RarityStyle For(Rarity rarity) => rarity switch
    {
        Rarity.Common => new("c8c8c8", "SIRADAN", 4, 0f, false, 0, CardIntro.Fade, false),
        Rarity.Rare => new("4da3ff", "NADİR", 6, 0.45f, false, 0, CardIntro.Slide, false),
        Rarity.Epic => new("b46bff", "DESTANSI", 8, 0.7f, true, 14, CardIntro.Grow, false),
        Rarity.Legendary => new("ffb020", "★ EFSANEVİ ★", 10, 1f, true, 40, CardIntro.Burst, true),
        _ => throw new ArgumentOutOfRangeException(nameof(rarity)),
    };
}
