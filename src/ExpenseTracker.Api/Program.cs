using System.Text.Json;
using System.Text.Json.Serialization;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Domain;
using ExpenseTracker.Api.Endpoints;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<BrisbaneClock>();
builder.Services.AddScoped<ExpenseService>();
builder.Services.AddHttpClient<IAiClient, GroqClient>(c => c.Timeout = TimeSpan.FromSeconds(60));

// Tests register their own (in-memory) database
if (!builder.Environment.IsEnvironment("Testing"))
{
    var connectionString = builder.Configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("Connection string 'Default' is not configured");

    builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connectionString, sql =>
        // The free Azure SQL database pauses after 15 idle minutes; the first connection wakes it up
        // and can fail while it resumes, so transient errors are retried.
        sql.EnableRetryOnFailure(maxRetryCount: 6, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null)));
}

var app = builder.Build();

await ApplyMigrationsAsync(app);

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Ok(new { ok = true }));
app.MapExpenseEndpoints();
app.MapStatsEndpoints();
app.MapSettingsEndpoints();
app.MapAnalyzeEndpoints();
app.MapWalletEndpoints();

// Unknown API routes are 404s; everything else is the React app (client-side routing)
app.MapFallback("/api/{**rest}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

static async Task ApplyMigrationsAsync(WebApplication app)
{
    if (!app.Configuration.GetValue("RUN_MIGRATIONS", true)) return;
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (!db.Database.IsRelational()) return;
    try
    {
        await db.Database.MigrateAsync();
    }
    catch (Exception ex)
    {
        // Don't take the site down if the database is unreachable at startup; requests will retry
        app.Logger.LogError(ex, "Database migration failed at startup");
    }
}

public partial class Program;
