using System.Text.Json;
using System.Text.Json.Serialization;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Domain;
using ExpenseTracker.Api.Endpoints;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

// The Neon tables (owned by ControlGastos/Drizzle) use "timestamp without time zone" holding UTC values;
// legacy mode lets Npgsql write DateTime.UtcNow into those columns as-is.
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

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

    // Shared Neon (PostgreSQL) database. No migrations here: the schema is managed by ControlGastos (Drizzle).
    builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connectionString, pg => pg
        .MapEnum<EntryType>("entry_type")
        .MapEnum<Frequency>("frequency")
        .EnableRetryOnFailure()));
}

var app = builder.Build();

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

public partial class Program;
