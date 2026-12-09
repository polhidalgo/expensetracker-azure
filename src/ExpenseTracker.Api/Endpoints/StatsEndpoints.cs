using System.Globalization;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Domain;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Endpoints;

public record CategoryTotal(string Category, decimal Total);

public record MonthlySummary(
    string Month,          // "Dec 2026"
    string MonthKey,       // "2026-12"
    decimal VariableTotal,
    decimal FixedTotal,
    decimal TotalSpent,    // variable + fixed
    decimal MonthlyBudget,
    decimal Savings,       // budget − fixed − variable
    List<CategoryTotal> ByCategory);

public static class StatsEndpoints
{
    public static void MapStatsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/stats", async (int? months, AppDbContext db, BrisbaneClock clock, ExpenseService svc, CancellationToken ct) =>
        {
            var monthsBack = Math.Clamp(months ?? 6, 1, 24);
            var settings = await svc.GetSettingsAsync(ct);
            var recurring = await db.RecurringExpenses.AsNoTracking().ToListAsync(ct);
            return await BuildAsync(db, clock.Today, monthsBack, settings.WeeklyBudget, recurring, ct);
        });
    }

    internal static async Task<List<MonthlySummary>> BuildAsync(AppDbContext db, DateOnly today, int monthsBack,
        decimal weeklyBudget, List<RecurringExpense> recurring, CancellationToken ct)
    {
        var earliest = await db.Expenses.MinAsync(e => (DateOnly?)e.Date, ct);
        if (earliest is null) return []; // nothing logged yet

        var monthlyBudget = BudgetMath.MonthlyBudget(weeklyBudget);
        var monthlyFixed = recurring.Sum(BudgetMath.Monthly);
        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        var rangeStart = thisMonth.AddMonths(-(monthsBack - 1));
        var earliestMonth = new DateOnly(earliest.Value.Year, earliest.Value.Month, 1);

        // A personal app has a few hundred rows a month: load the range once and group in memory
        var rows = await db.Expenses.AsNoTracking()
            .Where(e => e.Date >= rangeStart)
            .Select(e => new { e.Date, e.Category, e.Price })
            .ToListAsync(ct);

        var summaries = new List<MonthlySummary>();
        for (var i = monthsBack - 1; i >= 0; i--)
        {
            var start = thisMonth.AddMonths(-i);
            var end = start.AddMonths(1);
            var byCategory = rows
                .Where(r => r.Date >= start && r.Date < end)
                .GroupBy(r => r.Category)
                .Select(g => new CategoryTotal(g.Key, g.Sum(x => x.Price)))
                .OrderByDescending(c => c.Total)
                .ToList();
            var variable = byCategory.Sum(c => c.Total);

            // Skip months before the user started using the app
            if (variable == 0 && start < earliestMonth) continue;

            summaries.Add(new MonthlySummary(
                start.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                start.ToString("yyyy-MM", CultureInfo.InvariantCulture),
                variable,
                monthlyFixed,
                variable + monthlyFixed,
                monthlyBudget,
                monthlyBudget - monthlyFixed - variable,
                byCategory));
        }
        return summaries;
    }
}
