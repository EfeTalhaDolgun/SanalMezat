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
        if (LinkPattern().IsMatch(text))
            return false;

        var normalized = Normalize(text);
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

    internal static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var raw in text.ToLower(Turkish))
        {
            var c = Fold(raw);
            if (c is < 'a' or > 'z')
                continue; // drops separators, digits that aren't leetspeak, punctuation
            if (builder.Length > 0 && builder[^1] == c)
                continue; // "koooootu" -> "kotu"
            builder.Append(c);
        }
        return builder.ToString();
    }

    private static char Fold(char c) => c switch
    {
        'ı' or '1' => 'i',
        'ş' or '5' or '$' => 's',
        'ğ' => 'g',
        'ü' => 'u',
        'ö' or '0' => 'o',
        'ç' => 'c',
        '3' => 'e',
        '4' or '@' => 'a',
        '7' => 't',
        _ => c,
    };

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
