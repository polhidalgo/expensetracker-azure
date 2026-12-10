using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ExpenseTracker.Api.Domain;

public static partial class MerchantMatcher
{
    /// <summary>Name used when a payment arrives without a merchant.</summary>
    public const string Unknown = "Apple Pay";

    // Words that don't identify a shop: generic venue words, legal suffixes, states
    // and payment-processor prefixes that banks add (e.g. "SQ *HILL STATION CAFE")
    private static readonly HashSet<string> Generic =
    [
        "the", "and", "of", "cafe", "coffee", "restaurant", "bar", "kitchen", "shop", "store",
        "pty", "ltd", "co", "group", "australia", "au", "qld", "nsw", "vic", "sa", "wa", "tas", "nt", "act",
        "sq", "sp", "paypal", "pp", "eftpos", "visa", "mastercard", "purchase", "card",
    ];

    /// <summary>
    /// True when two merchant names likely refer to the same shop, e.g.
    /// "Hill Station Cafe &amp; Restaurant" (Wallet) and "HILL STATION CAFE &amp; SPRING HILL QLDAU" (bank).
    /// Matches when the first distinctive word (usually the brand) is the same, or when they
    /// share at least two distinctive words. Suburb words alone ("Spring Hill") don't match.
    /// An unknown merchant matches anything (amount and time decide).
    /// </summary>
    public static bool SameMerchant(string a, string b)
    {
        if (a == Unknown || b == Unknown) return true;
        var ta = Tokens(a);
        var tb = Tokens(b);
        if (ta.Count == 0 || tb.Count == 0)
            return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        if (ta[0] == tb[0]) return true;
        return ta.Intersect(tb).Count() >= 2;
    }

    /// <summary>Distinctive words of a merchant name, in order.</summary>
    internal static List<string> Tokens(string name)
    {
        var lower = RemoveAccents(name.ToLowerInvariant()).Replace("'", "").Replace("’", "");
        return NonWord().Split(lower)
            .Where(t => t.Length > 1 && !Generic.Contains(t))
            .ToList();
    }
    /// <summary>Normalizes a merchant name for logging and matching.</summary>
    internal static string Normalize(string text) => NonWord().Replace(text.ToLowerInvariant(), " ").Trim();

    private static string RemoveAccents(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        }
        return sb.ToString();
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonWord();
}
