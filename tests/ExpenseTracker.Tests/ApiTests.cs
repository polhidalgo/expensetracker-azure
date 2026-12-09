using System.Net;
using System.Net.Http.Json;

namespace ExpenseTracker.Tests;

public class ApiTests
{
    [Fact]
    public async Task Create_list_and_delete_expense()
    {
        using var app = new TestApp();
        var client = app.CreateClient();

        var created = await client.PostAsJsonAsync("/api/expenses",
            new { category = "Groceries", price = 45.8, date = "2026-12-08", description = "Woolworths", entryType = "manual" },
            TestApp.Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await TestApp.ReadJson(created)).GetProperty("id").GetGuid();

        var dashboard = await TestApp.ReadJson(await client.GetAsync("/api/dashboard"));
        Assert.Equal("2026-12-07", dashboard.GetProperty("weekStart").GetString());
        Assert.Equal("2026-12-08", dashboard.GetProperty("today").GetString());
        Assert.Equal(500m, dashboard.GetProperty("weeklyBudget").GetDecimal());
        var item = Assert.Single(dashboard.GetProperty("expenses").EnumerateArray());
        Assert.Equal("manual", item.GetProperty("entryType").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/expenses/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/expenses/{id}")).StatusCode);
    }

    [Fact]
    public async Task Create_expense_validates_input()
    {
        using var app = new TestApp();

        var response = await app.CreateClient().PostAsJsonAsync("/api/expenses",
            new { category = "", price = 0, date = "2026-12-08", entryType = "manual" }, TestApp.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Budget_and_recurring_expenses_feed_the_dashboard()
    {
        using var app = new TestApp();
        var client = app.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/settings", new { weeklyBudget = 600 })).StatusCode);
        var rec = await client.PostAsJsonAsync("/api/recurring",
            new { name = "Rent", amount = 520, frequency = "monthly", category = "Utilities" }, TestApp.Json);
        Assert.Equal(HttpStatusCode.Created, rec.StatusCode);

        var dashboard = await TestApp.ReadJson(await client.GetAsync("/api/dashboard"));
        Assert.Equal(600m, dashboard.GetProperty("weeklyBudget").GetDecimal());
        Assert.Equal(120m, dashboard.GetProperty("amortizedWeekly").GetDecimal());

        var list = await TestApp.ReadJson(await client.GetAsync("/api/recurring"));
        var id = Assert.Single(list.EnumerateArray()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/recurring/{id}")).StatusCode);
    }

    [Fact]
    public async Task History_excludes_current_week()
    {
        using var app = new TestApp();
        var client = app.CreateClient();
        foreach (var date in new[] { "2026-11-30", "2026-12-02", "2026-12-08" })
        {
            await client.PostAsJsonAsync("/api/expenses",
                new { category = "Coffee", price = 5, date, entryType = "manual" }, TestApp.Json);
        }

        var history = await TestApp.ReadJson(await client.GetAsync("/api/history"));

        var week = Assert.Single(history.GetProperty("weeks").EnumerateArray());
        Assert.Equal("2026-11-30", week.GetProperty("weekStart").GetString());
        Assert.Equal(10m, week.GetProperty("total").GetDecimal());
        Assert.Equal(2, week.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Stats_start_at_first_month_with_expenses()
    {
        using var app = new TestApp();
        var client = app.CreateClient();

        var empty = await TestApp.ReadJson(await client.GetAsync("/api/stats"));
        Assert.Equal(0, empty.GetArrayLength());

        await client.PostAsJsonAsync("/api/expenses", new { category = "Coffee", price = 10, date = "2026-11-15", entryType = "manual" }, TestApp.Json);
        await client.PostAsJsonAsync("/api/expenses", new { category = "Groceries", price = 90, date = "2026-12-03", entryType = "manual" }, TestApp.Json);

        var stats = (await TestApp.ReadJson(await client.GetAsync("/api/stats?months=6"))).EnumerateArray().ToList();

        Assert.Equal(2, stats.Count);
        Assert.Equal("Nov 2026", stats[0].GetProperty("month").GetString());
        Assert.Equal("2026-12", stats[1].GetProperty("monthKey").GetString());
        Assert.Equal(90m, stats[1].GetProperty("variableTotal").GetDecimal());
    }

    [Fact]
    public async Task Analyze_returns_ai_extraction()
    {
        using var app = new TestApp();
        var form = new MultipartFormDataContent();
        var image = new ByteArrayContent([1, 2, 3]);
        image.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        form.Add(image, "image", "receipt.png");

        var response = await app.CreateClient().PostAsync("/api/analyze", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await TestApp.ReadJson(response);
        Assert.Equal("Groceries", json.GetProperty("category").GetString());
        Assert.Equal(45.80m, json.GetProperty("price").GetDecimal());
        Assert.Equal("2026-12-01", json.GetProperty("date").GetString());
    }

    [Fact]
    public async Task Unknown_api_route_is_404()
    {
        using var app = new TestApp();

        Assert.Equal(HttpStatusCode.NotFound, (await app.CreateClient().GetAsync("/api/nope")).StatusCode);
    }
}
