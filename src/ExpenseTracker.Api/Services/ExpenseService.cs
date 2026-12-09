using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Services;

public class ExpenseService(AppDbContext db, BrisbaneClock clock)
{
    public async Task<Expense> CreateAsync(string category, decimal price, DateOnly date, string? description,
        EntryType entryType, CancellationToken ct = default)
    {
        var expense = new Expense
        {
            Category = category.Trim(),
            Price = Math.Round(price, 2, MidpointRounding.AwayFromZero),
            Date = date,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            EntryType = entryType,
            WeekStart = BrisbaneClock.GetMonday(date),
            CreatedAt = clock.UtcNow,
        };
        db.Expenses.Add(expense);
        await db.SaveChangesAsync(ct);
        return expense;
    }

    /// <summary>Returns the settings row, creating it with the default budget if it doesn't exist.</summary>
    public async Task<AppSettings> GetSettingsAsync(CancellationToken ct = default)
    {
        var settings = await db.Settings.FirstOrDefaultAsync(s => s.Id == 1, ct);
        if (settings is not null) return settings;

        settings = new AppSettings { Id = 1, WeeklyBudget = 500m, UpdatedAt = clock.UtcNow };
        db.Settings.Add(settings);
        await db.SaveChangesAsync(ct);
        return settings;
    }

    /// <summary>Weekly amortised cost of all recurring expenses.</summary>
    public async Task<decimal> GetAmortizedWeeklyAsync(CancellationToken ct = default)
    {
        var recurring = await db.RecurringExpenses.AsNoTracking().ToListAsync(ct);
        return recurring.Sum(BudgetMath.Weekly);
    }
}
