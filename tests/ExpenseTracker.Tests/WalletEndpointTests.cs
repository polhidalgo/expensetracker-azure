using System.Net;
using System.Net.Http.Json;
using ExpenseTracker.Api.Data;

namespace ExpenseTracker.Tests;

public class WalletEndpointTests
{
    private const string NotificationJson =
        "{\"expense\": true, \"merchant\": \"Hill Station Cafe\", \"amount\": 4.5, \"category\": \"Coffee\"}";

    [Fact]
    public async Task Rejects_missing_or_wrong_token()
    {
        using var app = new TestApp();
        var anonymous = app.CreateClient();

        var response = await anonymous.PostAsJsonAsync("/api/wallet", new { merchant = "X", amount = "1" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Token incorrecto", (await TestApp.ReadJson(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Rejects_zero_amount_with_message_for_the_shortcut()
    {
        using var app = new TestApp();

        var response = await app.WalletClient().PostAsJsonAsync("/api/wallet", new { merchant = "X", amount = "0.0" });

        Assert.Equal((HttpStatusCode)422, response.StatusCode);
        Assert.StartsWith("Importe no válido", (await TestApp.ReadJson(response)).GetProperty("message").GetString());
    }

    [Fact]
    public async Task Empty_manual_test_run_returns_422()
    {
        using var app = new TestApp();

        var response = await app.WalletClient().PostAsJsonAsync("/api/wallet", new { title = "", body = "" });

        Assert.Equal((HttpStatusCode)422, response.StatusCode);
    }

    [Fact]
    public async Task Saves_wallet_payment_with_Brisbane_date_and_ai_category()
    {
        using var app = new TestApp();
        app.Time.Now = new DateTimeOffset(2026, 12, 8, 23, 30, 0, TimeSpan.Zero); // Wed 9 Dec 09:30 Brisbane
        app.Ai.Chat = _ => "Coffee";

        var response = await app.WalletClient().PostAsJsonAsync("/api/wallet",
            new { merchant = "Hill Station Cafe & Restaurant", amount = "A$4.50", card = "Mastercard" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Registrado: $4.50 · Coffee", (await TestApp.ReadJson(response)).GetProperty("message").GetString());
        var expense = Assert.Single(await app.ExpensesAsync());
        Assert.Equal(new DateOnly(2026, 12, 9), expense.Date);
        Assert.Equal(new DateOnly(2026, 12, 7), expense.WeekStart);
        Assert.Equal(EntryType.Wallet, expense.EntryType);
        Assert.Equal(4.50m, expense.Price);
    }

    [Fact]
    public async Task Bank_notification_after_wallet_payment_is_a_duplicate()
    {
        using var app = new TestApp();
        var client = app.WalletClient();
        app.Ai.Chat = p => p.Contains("push notification") ? NotificationJson : "Coffee";

        await client.PostAsJsonAsync("/api/wallet", new { merchant = "Hill Station Cafe & Restaurant", amount = "A$4.50" });
        app.Time.Advance(TimeSpan.FromMinutes(5));
        var response = await client.PostAsJsonAsync("/api/wallet",
            new { title = "CommBank", body = "You spent $4.50 at HILL STATION CAFE & SPRING HILL QLDAU" });

        var json = await TestApp.ReadJson(response);
        Assert.True(json.GetProperty("duplicate").GetBoolean());
        Assert.Single(await app.ExpensesAsync());
    }

    [Fact]
    public async Task Bank_notification_40_minutes_later_is_a_new_expense()
    {
        using var app = new TestApp();
        var client = app.WalletClient();
        app.Ai.Chat = p => p.Contains("push notification") ? NotificationJson : "Coffee";

        await client.PostAsJsonAsync("/api/wallet", new { merchant = "Hill Station Cafe & Restaurant", amount = "A$4.50" });
        app.Time.Advance(TimeSpan.FromMinutes(40));
        await client.PostAsJsonAsync("/api/wallet", new { title = "CommBank", body = "You spent $4.50 at HILL STATION CAFE" });

        var expenses = await app.ExpensesAsync();
        Assert.Equal(2, expenses.Count);
        Assert.Contains(expenses, e => e.EntryType == EntryType.Bank && e.Description == "Hill Station Cafe");
    }

    [Fact]
    public async Task Same_source_two_identical_purchases_5_minutes_apart_both_count()
    {
        using var app = new TestApp();
        var client = app.WalletClient();

        await client.PostAsJsonAsync("/api/wallet", new { merchant = "Hill Station Cafe", amount = "4.50" });
        app.Time.Advance(TimeSpan.FromMinutes(5));
        await client.PostAsJsonAsync("/api/wallet", new { merchant = "Hill Station Cafe", amount = "4.50" });

        Assert.Equal(2, (await app.ExpensesAsync()).Count);
    }

    [Fact]
    public async Task Same_notification_on_both_phones_within_2_minutes_counts_once()
    {
        using var app = new TestApp();
        var client = app.WalletClient();
        app.Ai.Chat = _ => NotificationJson;
        var body = new { title = "CommBank", body = "You spent $4.50 at HILL STATION CAFE" };

        await client.PostAsJsonAsync("/api/wallet", body);
        app.Time.Advance(TimeSpan.FromMinutes(1));
        await client.PostAsJsonAsync("/api/wallet", body);

        Assert.Single(await app.ExpensesAsync());
    }

    [Fact]
    public async Task Different_shop_same_amount_is_not_a_duplicate()
    {
        using var app = new TestApp();
        var client = app.WalletClient();

        await client.PostAsJsonAsync("/api/wallet", new { merchant = "Hill Station Cafe & Restaurant", amount = "4.50" });
        app.Ai.Chat = _ => "{\"expense\": true, \"merchant\": \"Coles Spring Hill\", \"amount\": 4.5, \"category\": \"Groceries\"}";
        await client.PostAsJsonAsync("/api/wallet", new { title = "CommBank", body = "You spent $4.50 at COLES SPRING HILL" });

        Assert.Equal(2, (await app.ExpensesAsync()).Count);
    }

    [Fact]
    public async Task Incoming_money_notification_is_ignored()
    {
        using var app = new TestApp();
        app.Ai.Chat = _ => "{\"expense\": false, \"merchant\": null, \"amount\": 250, \"category\": \"Other\"}";

        var response = await app.WalletClient().PostAsJsonAsync("/api/wallet",
            new { title = "CommBank", body = "You received $250.00 from J SMITH" });

        Assert.True((await TestApp.ReadJson(response)).GetProperty("ignored").GetBoolean());
        Assert.Empty(await app.ExpensesAsync());
    }

    [Fact]
    public async Task Regex_fallback_reads_notification_when_ai_is_not_configured()
    {
        using var app = new TestApp();
        app.Ai.IsConfigured = false;
        var client = app.WalletClient();

        await client.PostAsJsonAsync("/api/wallet", new { title = "CommBank", body = "You spent $4.50 at HILL STATION CAFE" });
        await client.PostAsJsonAsync("/api/wallet", new { title = "CommBank", body = "You received $100.00 from JOHN" });

        var expense = Assert.Single(await app.ExpensesAsync());
        Assert.Equal(4.50m, expense.Price);
        Assert.Equal("HILL STATION CAFE", expense.Description);
        Assert.Equal(EntryType.Bank, expense.EntryType);
        Assert.Equal("Other", expense.Category);
    }

    [Fact]
    public async Task Invalid_json_returns_400()
    {
        using var app = new TestApp();
        var content = new StringContent("not json", System.Text.Encoding.UTF8, "application/json");

        var response = await app.WalletClient().PostAsync("/api/wallet", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Charge_of_a_fixed_expense_is_not_logged()
    {
        using var app = new TestApp();
        await app.CreateClient().PostAsJsonAsync("/api/recurring",
            new { name = "Internet", amount = 95, frequency = "monthly", matchText = "Superloop" }, TestApp.Json);
        app.Ai.Chat = _ => "{\"expense\": true, \"merchant\": \"Superloop\", \"amount\": 95, \"category\": \"Utilities\"}";

        var response = await app.WalletClient().PostAsJsonAsync("/api/wallet",
            new { title = "CommBank", body = "You paid $95.00 to PayTo SUPERLOOP broadband Pty Ltd 0123456" });

        var json = await TestApp.ReadJson(response);
        Assert.True(json.GetProperty("ignored").GetBoolean());
        Assert.Equal("Internet", json.GetProperty("fixedExpense").GetString());
        Assert.Empty(await app.ExpensesAsync());
    }
}
