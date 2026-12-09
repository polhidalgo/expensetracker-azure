namespace ExpenseTracker.Api.Domain;

public static class Categories
{
    public static readonly string[] All =
    [
        "Groceries", "Restaurant", "Transport", "Coffee", "Entertainment",
        "Health", "Shopping", "Utilities", "Other",
    ];

    /// <summary>Returns the canonical label for a category name, or "Other" if it isn't one of ours.</summary>
    public static string Normalize(string? value) =>
        All.FirstOrDefault(c => string.Equals(c, value?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Other";

    /// <summary>First category label contained in a free-text AI answer, or "Other".</summary>
    public static string FromAnswer(string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer)) return "Other";
        var exact = All.FirstOrDefault(c => string.Equals(c, answer.Trim(), StringComparison.OrdinalIgnoreCase));
        return exact ?? All.FirstOrDefault(c => answer.Contains(c, StringComparison.OrdinalIgnoreCase)) ?? "Other";
    }
}
