namespace SanalMezat.Core.Commands;

/// <summary>Parses chat bid commands like "!500".</summary>
public static class BidCommandParser
{
    public static bool TryParse(string? message, out long amount)
    {
        amount = 0;
        if (string.IsNullOrWhiteSpace(message))
            return false;

        var text = message.Trim();
        if (text.Length < 2 || text[0] != '!')
            return false;

        var digits = text.AsSpan(1);
        foreach (var c in digits)
        {
            if (c is < '0' or > '9')
                return false;
        }

        return long.TryParse(digits, out amount) && amount > 0;
    }
}
