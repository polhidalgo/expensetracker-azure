using ExpenseTracker.Api.Data;

namespace ExpenseTracker.Api.Domain;

public static class BudgetMath
{
    /// <summary>Weekly share of a recurring expense: biweekly / 2, monthly × 12 / 52.</summary>
    public static decimal Weekly(RecurringExpense r) =>
        r.Frequency == Frequency.Biweekly ? r.Amount / 2 : r.Amount * 12 / 52;

    /// <summary>Monthly cost of a recurring expense: biweekly × 2, monthly as is.</summary>
    public static decimal Monthly(RecurringExpense r) =>
        r.Frequency == Frequency.Biweekly ? r.Amount * 2 : r.Amount;

    public static decimal MonthlyBudget(decimal weeklyBudget) => weeklyBudget * 52 / 12;
}
