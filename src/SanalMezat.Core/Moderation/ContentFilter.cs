using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SanalMezat.Core.Moderation;

/// <summary>
/// Keeps offensive names/messages and links off the stream. Text is normalized first
/// (Turkish letters, leetspeak, separators, stretched letters) so simple evasions are caught.
/// Matching is substring-based on purpose: it errs on the side of hiding.
/// </summary>
public sealed partial class ContentFilter
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    private readonly string[] _blocked;

    public ContentFilter(IEnumerable<string> blockedWords)
    {
        _blocked = blockedWords
            .Select(Normalize)
            .Where(w => w.Length > 0)
            .Distinct()
            .ToArray();
    }

    /// <summary>Allows nothing to be blocked except links.</summary>
    public static ContentFilter Empty { get; } = new([]);

    /// <summary>Blocklist file format: one word per line, '#' starts a comment.</summary>
    public static ContentFilter FromLines(IEnumerable<string> lines) =>
        new(lines.Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')));

    public bool IsClean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return true;
        if (LinkPattern().IsMatch(LinkCandidate(text)))
            return false;

        var normalized = Normalize(text, out var hasUncheckableLetters);
        if (hasUncheckableLetters)
            return false; // letters we can't map to a-z can't be checked, so they are not shown

        foreach (var word in _blocked)
        {
            if (normalized.Contains(word, StringComparison.Ordinal))
                return false;
        }
        return true;
    }

    /// <summary>Returns the name if clean, otherwise a stable neutral alias.</summary>
    public string SafeDisplayName(string userId, string displayName) =>
        IsClean(displayName) ? displayName : $"izleyici-{StableHash(userId):x4}";

    internal static string Normalize(string text) => Normalize(text, out _);

    /// <summary>
    /// Lowercases (Turkish rules), decomposes (NFKD: fullwidth → ASCII, accents split off),
    /// drops combining marks, folds leetspeak and Cyrillic/Greek look-alikes to a–z,
    /// removes separators and collapses repeated letters.
    /// </summary>
    private static string Normalize(string text, out bool hasUncheckableLetters)
    {
        hasUncheckableLetters = false;
        var decomposed = text.ToLower(Turkish).Normalize(NormalizationForm.FormKD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var raw in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark)
                continue; // "ş" = "s" + cedilla, "é" = "e" + acute
            var c = Fold(char.ToLowerInvariant(raw));
            if (c is < 'a' or > 'z')
            {
                if (char.IsLetter(c))
                    hasUncheckableLetters = true;
                continue; // separators, emoji, punctuation, non-leet digits
            }
            if (builder.Length > 0 && builder[^1] == c)
                continue; // "koooootu" -> "kotu"
            builder.Append(c);
        }
        return builder.ToString();
    }

    private static char Fold(char c) => c switch
    {
        'ı' or '1' => 'i',
        '5' or '$' => 's',
        '0' => 'o',
        '3' => 'e',
        '4' or '@' => 'a',
        '7' => 't',
        // Cyrillic look-alikes
        'а' => 'a',
        'в' => 'b',
        'е' or 'ё' => 'e',
        'к' => 'k',
        'м' => 'm',
        'н' => 'h',
        'о' => 'o',
        'р' => 'p',
        'с' => 'c',
        'т' => 't',
        'у' => 'y',
        'х' => 'x',
        'і' => 'i',
        'ј' => 'j',
        'ѕ' => 's',
        'ԁ' => 'd',
        'ԛ' => 'q',
        'ԝ' => 'w',
        // Greek look-alikes
        'α' => 'a',
        'β' => 'b',
        'ε' => 'e',
        'ι' => 'i',
        'κ' => 'k',
        'ν' => 'v',
        'ο' => 'o',
        'ρ' => 'p',
        'τ' => 't',
        'υ' => 'u',
        'χ' => 'x',
        _ => c,
    };

    /// <summary>Folds dot look-alikes and spacing around dots so "site . com" / "site。com" are caught.</summary>
    private static string LinkCandidate(string text)
    {
        var folded = text.Normalize(NormalizationForm.FormKC)
            .Replace('。', '.').Replace('｡', '.').Replace('․', '.').Replace('·', '.');
        return SpacedDot().Replace(folded, ".");
    }

    [GeneratedRegex(@"\s*\.\s*")]
    private static partial Regex SpacedDot();

    private static ushort StableHash(string value)
    {
        // FNV-1a: stable across processes (string.GetHashCode is randomized).
        var hash = 2166136261u;
        foreach (var c in value)
        {
            hash ^= c;
            hash *= 16777619u;
        }
        return (ushort)(hash ^ (hash >> 16));
    }

    [GeneratedRegex(@"https?://|www\.|\.(com|net|org|io|gg|ly|me|tv|tr|xyz)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LinkPattern();
}
