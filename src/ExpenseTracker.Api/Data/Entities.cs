namespace ExpenseTracker.Api.Data;

/// <summary>How an expense was logged. "Wallet" and "Bank" come from the iPhone automations.</summary>
public enum EntryType
{
    Manual,
    Photo,
    Screenshot,
    Wallet,
    Bank,
}

public enum Frequency
{
    Biweekly,
    Monthly,
    Weekly,
}

public class Expense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Category { get; set; }
    public decimal Price { get; set; }
    public DateOnly Date { get; set; }
    public string? Description { get; set; }
    public EntryType EntryType { get; set; } = EntryType.Manual;
    /// <summary>Monday of the week the expense belongs to.</summary>
    public DateOnly WeekStart { get; set; }
    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>Single-row table (Id = 1).</summary>
public class AppSettings
{
    public int Id { get; set; } = 1;
    public decimal WeeklyBudget { get; set; } = 500m;
    public DateTime UpdatedAt { get; set; }
}

public class RecurringExpense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public decimal Amount { get; set; }
    public Frequency Frequency { get; set; }
    public string Category { get; set; } = "Utilities";
    public DateTime CreatedAt { get; set; }
    public string? MatchText { get; set; }  
}
