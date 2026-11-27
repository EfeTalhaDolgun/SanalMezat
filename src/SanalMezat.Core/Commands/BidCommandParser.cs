using System.Text.RegularExpressions;

namespace SanalMezat.Core.Commands;

/// <summary>
/// Parses chat bid commands like "!500". Also accepts thousands separators ("!1.000", "!1,000")
/// and the currency name after the amount ("!1000 altın"). Anything ambiguous is rejected.
/// </summary>
public static partial class BidCommandParser
{
    [GeneratedRegex(
        """^!(?:(?<n>[0-9]{1,3}(?<sep>[.,])[0-9]{3}(?:\k<sep>[0-9]{3})*)|(?<n>[0-9]+))\s*(?:alt[ıi]n)?$""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BidPattern();

    public static bool TryParse(string? message, out long amount)
    {
        amount = 0;
        if (string.IsNullOrWhiteSpace(message))
            return false;

        var match = BidPattern().Match(message.Trim());
        if (!match.Success)
            return false;

        var digits = match.Groups["n"].Value.Replace(".", "").Replace(",", "");
        return long.TryParse(digits, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out amount) && amount > 0;
    }
}
