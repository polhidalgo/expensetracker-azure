using ExpenseTracker.Api.Data;

namespace ExpenseTracker.Api.Domain;

public static class BudgetMath
{
    /// <summary>Weekly share of a recurring expense: biweekly / 2, monthly × 12 / 52.</summary>
    public static decimal Weekly(RecurringExpense r) => r.Frequency switch
        {
            Frequency.Weekly => r.Amount,
            Frequency.Biweekly => r.Amount / 2,
            Frequency.Monthly => r.Amount * 12 / 52,
            _ => throw new ArgumentOutOfRangeException(nameof(r), r.Frequency, "Unknown frequency"),
        };

    public static decimal Monthly(RecurringExpense r) => r.Frequency switch
        {
            Frequency.Weekly => r.Amount * 52 / 12,
            Frequency.Biweekly => r.Amount * 2,
            Frequency.Monthly => r.Amount,
            _ => throw new ArgumentOutOfRangeException(nameof(r), r.Frequency, "Unknown frequency"),
        };
    public static decimal MonthlyBudget(decimal weeklyBudget) => weeklyBudget * 52 / 12;
}
