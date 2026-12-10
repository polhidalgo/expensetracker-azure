using System.Text.Json;
using System.Text.Json.Serialization;
using ExpenseTracker.Api.Auth;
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

// Sign-in with Microsoft Entra ID, only when Auth:ClientId is configured (in Azure; never locally or in tests)
var authEnabled = builder.AddSignIn();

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

// The built React app is public (it holds no data): JS, CSS and icons are served before sign-in is checked.
// Hashed /assets files never change, so they are cached for a year; everything else (index.html, manifest,
// icons) is revalidated, so a deploy is picked up on the next open instead of loading deleted bundles.
var staticFiles = new StaticFileOptions
{
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl =
        ctx.Context.Request.Path.StartsWithSegments("/assets")
            ? "public, max-age=31536000, immutable"
            : "no-cache",
};
app.UseStaticFiles(staticFiles);

if (authEnabled)
{
    app.UseAuthentication();
    app.UseAuthorization();
}

app.MapGet("/api/health", () => Results.Ok(new { ok = true })).AllowAnonymous();
app.MapSignOut(authEnabled);
app.MapExpenseEndpoints();
app.MapStatsEndpoints();
app.MapSettingsEndpoints();
app.MapAnalyzeEndpoints();
app.MapWalletEndpoints();

// Unknown API routes are 404s; everything else (including "/") is the React app (client-side routing).
// With sign-in enabled, opening a page without a session goes to the Microsoft login first.
app.MapFallback("/api/{**rest}", () => Results.NotFound());
app.MapFallbackToFile("index.html", staticFiles);

app.Run();

public partial class Program;
