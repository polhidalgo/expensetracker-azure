using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Domain;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Endpoints;

public record DashboardResponse(
    DateOnly WeekStart,
    DateOnly Today,
    decimal WeeklyBudget,
    decimal AmortizedWeekly,
    List<Expense> Expenses);

public record CreateExpenseRequest(string? Category, decimal Price, DateOnly Date, string? Description, EntryType EntryType);

public record WeekSummary(DateOnly WeekStart, decimal Total, int Count);

public record HistoryResponse(decimal WeeklyBudget, decimal AmortizedWeekly, List<WeekSummary> Weeks);

public static class ExpenseEndpoints
{
    public static void MapExpenseEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        // Current week: expenses, budget and the weekly share of fixed expenses
        api.MapGet("/dashboard", async (AppDbContext db, BrisbaneClock clock, ExpenseService svc, CancellationToken ct) =>
        {
            var weekStart = clock.CurrentWeekStart;
            var expenses = await db.Expenses.AsNoTracking()
                .Where(e => e.WeekStart == weekStart)
                .OrderByDescending(e => e.Date).ThenByDescending(e => e.CreatedAt)
                .ToListAsync(ct);
            var settings = await svc.GetSettingsAsync(ct);
            var amortized = await svc.GetAmortizedWeeklyAsync(ct);
            return new DashboardResponse(weekStart, clock.Today, settings.WeeklyBudget, amortized, expenses);
        });

        api.MapPost("/expenses", async (CreateExpenseRequest req, ExpenseService svc, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Category) || req.Price <= 0 || req.Date == default)
                return Results.BadRequest(new { error = "Category, price and date are required" });
            if (req.EntryType is not (EntryType.Manual or EntryType.Photo or EntryType.Screenshot))
                return Results.BadRequest(new { error = "Invalid entry type" });

            var expense = await svc.CreateAsync(req.Category, req.Price, req.Date, req.Description, req.EntryType, ct);
            return Results.Created($"/api/expenses/{expense.Id}", expense);
        });

        api.MapDelete("/expenses/{id:guid}", async (Guid id, AppDbContext db, CancellationToken ct) =>
        {
            var expense = await db.Expenses.FindAsync([id], ct);
            if (expense is null) return Results.NotFound();
            db.Expenses.Remove(expense);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // Previous weeks (current week excluded), newest first
        api.MapGet("/history", async (AppDbContext db, BrisbaneClock clock, ExpenseService svc, CancellationToken ct) =>
        {
            var thisWeek = clock.CurrentWeekStart;
            var weeks = await db.Expenses.AsNoTracking()
                .Where(e => e.WeekStart != thisWeek)
                .GroupBy(e => e.WeekStart)
                .OrderByDescending(g => g.Key)
                .Select(g => new WeekSummary(g.Key, g.Sum(x => x.Price), g.Count()))
                .ToListAsync(ct);
            var settings = await svc.GetSettingsAsync(ct);
            var amortized = await svc.GetAmortizedWeeklyAsync(ct);
            return new HistoryResponse(settings.WeeklyBudget, amortized, weeks);
        });
    }
}
