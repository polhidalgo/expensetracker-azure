using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ExpenseTracker.Tests;

/// <summary>Controllable clock.</summary>
public class FakeTime(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
    public void Advance(TimeSpan by) => Now += by;
}

/// <summary>AI stand-in: answers come from <see cref="Chat"/>.</summary>
public class FakeAi : IAiClient
{
    public bool IsConfigured { get; set; } = true;
    public Func<string, string?> Chat { get; set; } = _ => "Other";
    public List<string> Prompts { get; } = [];

    public Task<string?> ChatAsync(string prompt, TimeSpan timeout, int maxTokens = 512, CancellationToken ct = default)
    {
        Prompts.Add(prompt);
        return Task.FromResult(Chat(prompt));
    }

    public Task<string> VisionAsync(string prompt, string imageDataUrl, CancellationToken ct = default) =>
        Task.FromResult("{\"category\": \"Groceries\", \"price\": 45.80, \"date\": \"2026-12-01\"}");
}

/// <summary>The real app with an in-memory database, fake clock and fake AI.</summary>
public class TestApp : WebApplicationFactory<Program>
{
    public const string Token = "test-token";

    // Tuesday 8 Dec 2026, 12:00 in Brisbane
    public FakeTime Time { get; } = new(new DateTimeOffset(2026, 12, 8, 2, 0, 0, TimeSpan.Zero));
    public FakeAi Ai { get; } = new();
    private readonly string _dbName = Guid.NewGuid().ToString();

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(c => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["WALLET_TOKEN"] = Token,
        }));
        builder.ConfigureServices(services =>
        {
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            services.RemoveAll<IAiClient>();
            services.AddSingleton<IAiClient>(Ai);
        });
    }

    public HttpClient WalletClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        return client;
    }

    public async Task<List<Expense>> ExpensesAsync()
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Expenses.AsNoTracking().ToListAsync();
    }

    public static async Task<JsonElement> ReadJson(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Json);
}
