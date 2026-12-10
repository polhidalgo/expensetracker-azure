using ExpenseTracker.Api.Data;

namespace ExpenseTracker.Api.Domain;

public static class RecurringMatcher
{
    /// <summary>
    /// True when a recurring expense matches a bank expense, based on the matchtext field.
    /// </summary>
    public static bool Matches(RecurringExpense recurring, decimal price, string merchant, string? notificationText)
    {
        if (recurring.Amount != price) return false;

        if (!string.IsNullOrWhiteSpace(recurring.MatchText))
        {
            var needle = $" {MerchantMatcher.Normalize(recurring.MatchText)} ";
            return $" {MerchantMatcher.Normalize(merchant)} ".Contains(needle)
                || $" {MerchantMatcher.Normalize(notificationText ?? "")} ".Contains(needle);
        }

        return merchant != MerchantMatcher.Unknown && MerchantMatcher.SameMerchant(recurring.Name, merchant);
    }
}