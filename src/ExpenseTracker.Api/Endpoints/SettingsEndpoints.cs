using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Domain;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Endpoints;

public record SettingsDto(decimal WeeklyBudget);

public record CreateRecurringRequest(string? Name, decimal Amount, Frequency Frequency, string? Category, string? MatchText);

public static class SettingsEndpoints
{
    public static void MapSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/settings", async (ExpenseService svc, CancellationToken ct) =>
            new SettingsDto((await svc.GetSettingsAsync(ct)).WeeklyBudget));

        api.MapPut("/settings", async (SettingsDto req, ExpenseService svc, AppDbContext db, BrisbaneClock clock, CancellationToken ct) =>
        {
            if (req.WeeklyBudget <= 0) return Results.BadRequest(new { error = "Please enter a valid budget" });
            var settings = await svc.GetSettingsAsync(ct);
            settings.WeeklyBudget = Math.Round(req.WeeklyBudget, 2);
            settings.UpdatedAt = clock.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new SettingsDto(settings.WeeklyBudget));
        });

        api.MapGet("/recurring", async (AppDbContext db, CancellationToken ct) =>
            await db.RecurringExpenses.AsNoTracking().OrderBy(r => r.CreatedAt).ToListAsync(ct));

        api.MapPost("/recurring", async (CreateRecurringRequest req, AppDbContext db, BrisbaneClock clock, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.Name) || req.Amount <= 0)
                return Results.BadRequest(new { error = "Name and amount are required" });

            var recurring = new RecurringExpense
            {
                Name = req.Name.Trim(),
                Amount = Math.Round(req.Amount, 2),
                Frequency = req.Frequency,
                Category = Categories.Normalize(req.Category ?? "Utilities"),
                MatchText = string.IsNullOrWhiteSpace(req.MatchText) ? null : req.MatchText.Trim(),
                CreatedAt = clock.UtcNow,
            };
            db.RecurringExpenses.Add(recurring);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/recurring/{recurring.Id}", recurring);
        });

        api.MapDelete("/recurring/{id:guid}", async (Guid id, AppDbContext db, CancellationToken ct) =>
        {
            var recurring = await db.RecurringExpenses.FindAsync([id], ct);
            if (recurring is null) return Results.NotFound();
            db.RecurringExpenses.Remove(recurring);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
    }
}
