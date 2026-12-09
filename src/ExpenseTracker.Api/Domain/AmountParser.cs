using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ExpenseTracker.Api.Domain;

public static partial class AmountParser
{
    public const decimal Max = 10_000m;

    /// <summary>
    /// Accepts a number or text like "A$1,234.50", "$45.80" or "12,50 A$".
    /// The last "." or "," followed by 1–2 digits is the decimal separator.
    /// Returns null for missing, zero, negative or implausibly large amounts.
    /// </summary>
    public static decimal? Parse(object? raw)
    {
        decimal? value = raw switch
        {
            null => null,
            decimal d => d,
            double d => (decimal)d,
            int i => i,
            JsonElement { ValueKind: JsonValueKind.Number } el => el.GetDecimal(),
            JsonElement { ValueKind: JsonValueKind.String } el => ParseText(el.GetString()),
            JsonElement => null,
            _ => ParseText(raw.ToString()),
        };

        if (value is null || value <= 0 || value >= Max) return null;
        return Math.Round(value.Value, 2, MidpointRounding.AwayFromZero);
    }

    private static decimal? ParseText(string? text)
    {
        var s = NotNumber().Replace(text ?? "", "");
        if (s.Length == 0) return null;

        var lastSep = Math.Max(s.LastIndexOf('.'), s.LastIndexOf(','));
        if (lastSep != -1 && s.Length - lastSep - 1 <= 2)
        {
            s = s[..lastSep].Replace(".", "").Replace(",", "") + "." + s[(lastSep + 1)..];
        }
        else
        {
            s = s.Replace(".", "").Replace(",", "");
        }

        return decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var d) ? d : null;
    }

    [GeneratedRegex(@"[^\d.,-]")]
    private static partial Regex NotNumber();
}
