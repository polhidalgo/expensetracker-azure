using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ExpenseTracker.Api.Data;
using ExpenseTracker.Api.Domain;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Endpoints;

/// <summary>
/// Card payments from iOS Shortcuts automations.
///
/// POST /api/wallet
/// Authorization: Bearer &lt;WALLET_TOKEN&gt;
///
/// Wallet "Transaction" trigger (structured fields):
///   { "merchant": "Woolworths", "amount": "A$45.80", "card": "ANZ Visa", "date": "2026-12-08" }
///
/// Bank app "Notification" trigger (free text; merchant and amount are extracted):
///   { "title": "CommBank", "body": "You spent $4.50 at HILL STATION CAFE ..." }
///
/// Every response carries a "message" the shortcut can show as a notification.
/// </summary>
public static partial class WalletEndpoints
{
    public static void MapWalletEndpoints(this IEndpointRouteBuilder app)
    {
        // The shortcuts can't sign in interactively: this route checks its own Bearer token instead
        app.MapPost("/api/wallet", HandleAsync).AllowAnonymous();
    }

    internal record ParsedNotification(bool Expense, string? Merchant, object? Amount, string? Category, string Source);

    private static async Task<IResult> HandleAsync(HttpRequest request, IConfiguration config, AppDbContext db,
        ExpenseService expenses, IAiClient ai, BrisbaneClock clock, ILoggerFactory loggers, CancellationToken ct)
    {
        var logger = loggers.CreateLogger("Wallet");
        // Logged with every response so each request can be traced in the App Service log stream (never the token)
        var log = new Dictionary<string, object?>
        {
            ["hasAuthHeader"] = request.Headers.ContainsKey("Authorization"),
            ["userAgent"] = request.Headers.UserAgent.ToString(),
        };

        IResult Reply(int status, object data, string message)
        {
            logger.LogInformation("[wallet] {Status} {Message} {Details}", status, message, JsonSerializer.Serialize(log));
            return Results.Json(data, statusCode: status);
        }

        var token = config["WALLET_TOKEN"];
        if (string.IsNullOrEmpty(token))
            return Reply(500, new { ok = false, message = "WALLET_TOKEN no configurado" }, "WALLET_TOKEN no configurado");
        if (!IsAuthorized(request.Headers.Authorization.ToString(), token))
            return Reply(401, new { ok = false, message = "Token incorrecto" }, "Token incorrecto");

        JsonElement body;
        try
        {
            using var doc = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
            body = doc.RootElement.Clone();
            if (body.ValueKind != JsonValueKind.Object) throw new JsonException();
        }
        catch (JsonException)
        {
            return Reply(400, new { ok = false, message = "JSON inválido" }, "JSON inválido");
        }

        log["input"] = body;
        object? merchantRaw = Str(body, "merchant");
        object? amountRaw = body.TryGetProperty("amount", out var amountEl) ? amountEl : null;
        string? category = null;
        var source = EntryType.Wallet;

        // Bank notification: no structured amount, only text to read it from
        var notificationText = string.Join(" — ",
            new[] { Str(body, "title"), Str(body, "body"), Str(body, "text") }.Where(s => !string.IsNullOrWhiteSpace(s)));
        var hasAmount = amountRaw is JsonElement a && !(a.ValueKind == JsonValueKind.String && a.GetString() == "")
                        && a.ValueKind != JsonValueKind.Null;
        if (notificationText.Length > 0 && !hasAmount)
        {
            source = EntryType.Bank;
            var parsed = await ParseNotificationAsync(notificationText, ai, logger, ct);
            log["parsed"] = parsed;
            if (!parsed.Expense)
                return Reply(200, new { ok = true, ignored = true, message = "ERROR: Not a expense" },
                    "ERROR: Not a expense");
            merchantRaw = parsed.Merchant;
            amountRaw = parsed.Amount;
            category = parsed.Category;
        }

        var price = AmountParser.Parse(amountRaw);
        if (price is null)
        {
            var shown = amountRaw is JsonElement el ? (el.ValueKind == JsonValueKind.String ? el.GetString() : el.GetRawText()) : amountRaw?.ToString();
            var msg = $"Importe no válido ({shown ?? ""}): añádelo a mano";
            return Reply(422, new { ok = false, message = msg }, msg);
        }

        var merchant = merchantRaw?.ToString()?.Trim() is { Length: > 0 } m ? m : MerchantMatcher.Unknown;
        var date = Str(body, "date") is { } ds && DateOnly.TryParseExact(ds, "yyyy-MM-dd", out var parsedDate)
            ? parsedDate : clock.Today;
        log["source"] = source.ToString();

        var fixedExpense = await FindFixedExpenseAsync(db, price.Value, merchant, notificationText, ct);
        if (fixedExpense is not null)
        {
            log["fixedExpense"] = new { fixedExpense.Id, fixedExpense.Name };
            var msg = FormattableString.Invariant($"Gasto fijo: {fixedExpense.Name} ${price.Value:0.00} (ya está en el presupuesto)");
            return Reply(200, new { ok = true, ignored = true, fixedExpense = fixedExpense.Name, price = price.Value, message = msg }, msg);
        }

        var duplicate = await FindDuplicateAsync(db, clock, merchant, price.Value, source, ct);
        if (duplicate is not null)
        {
            log["duplicateOf"] = new { duplicate.Id, duplicate.Description, Source = duplicate.EntryType.ToString() };
            var msg = FormattableString.Invariant($"Ya registrado: ${price.Value:0.00} · {duplicate.Description}");
            return Reply(200, new { ok = true, duplicate = true, price = price.Value, message = msg }, msg);
        }

        category ??= await CategorizeMerchantAsync(merchant, ai, ct);
        await expenses.CreateAsync(category, price.Value, date, merchant, source, ct);

        var ok = FormattableString.Invariant($"Registrado: ${price.Value:0.00} · {category}");
        return Reply(200, new { ok = true, category, price = price.Value, message = ok }, ok);
    }

    /// <summary>Constant-time comparison; hashing first makes both buffers the same length.</summary>
    internal static bool IsAuthorized(string header, string token)
    {
        var sent = BearerPrefix().Replace(header ?? "", "");
        return CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(sent)),
            SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    /// <summary>
    /// The same purchase can arrive twice: from the Wallet trigger and from the bank notification
    /// (which may come minutes later and names the shop differently), or from both partners' phones.
    /// A previous automatic expense counts as the same purchase when the amount is identical, the
    /// merchant names match loosely, and it was saved within:
    ///   - 30 minutes if it came from the other trigger
    ///   - 2 minutes if it came from the same trigger (so two real identical purchases still count)
    /// </summary>
    internal static async Task<Expense?> FindDuplicateAsync(AppDbContext db, BrisbaneClock clock, string merchant,
        decimal price, EntryType source, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var since = now.AddMinutes(-30);
        var sameSourceSince = now.AddMinutes(-2);

        var candidates = await db.Expenses.AsNoTracking()
            .Where(e => (e.EntryType == EntryType.Wallet || e.EntryType == EntryType.Bank)
                        && e.Price == price && e.CreatedAt > since)
            .ToListAsync(ct);

        return candidates.FirstOrDefault(e =>
            MerchantMatcher.SameMerchant(e.Description ?? "", merchant)
            && (e.EntryType != source || e.CreatedAt > sameSourceSince));
    }

    internal static async Task<RecurringExpense?> FindFixedExpenseAsync(AppDbContext db, decimal price, string merchant, string? notificationText, CancellationToken ct)
    {
        var candidades = await db.RecurringExpenses.AsNoTracking()
            .Where(r => r.Amount == price)
            .ToListAsync(ct);
            return candidades.FirstOrDefault(r => RecurringMatcher.Matches(r, price, merchant, notificationText));
    }

    /// <summary>Asks the AI for one of the app's categories; any failure or timeout falls back to "Other".</summary>
    private static async Task<string> CategorizeMerchantAsync(string merchant, IAiClient ai, CancellationToken ct)
    {
        if (!ai.IsConfigured || merchant == MerchantMatcher.Unknown) return "Other";
        var answer = await ai.ChatAsync(
            $"Classify this card payment merchant (Australia) into exactly one of these categories: {string.Join(", ", Categories.All)}.\n" +
            $"Merchant: \"{merchant}\"\nRespond with only the category name.",
            TimeSpan.FromSeconds(3), ct: ct);
        return Categories.FromAnswer(answer);
    }

    /// <summary>
    /// Reads a bank push notification. The AI extracts merchant, amount, category and whether it is
    /// money going out; if the AI is unavailable or answers badly, a regex fallback is used.
    /// </summary>
    internal static async Task<ParsedNotification> ParseNotificationAsync(string text, IAiClient ai, ILogger logger, CancellationToken ct)
    {
        if (ai.IsConfigured)
        {
            var answer = await ai.ChatAsync(
                "This is a push notification from an Australian bank app (CommBank).\n" +
                $"Notification: \"\"\"{text}\"\"\"\n\n" +
                "Return ONLY a JSON object: {\"expense\": boolean, \"merchant\": string|null, \"amount\": number|null, \"category\": string|null}\n" +
                "- expense: true only for a completed purchase or charge (money leaving the account). " +
                "false for incoming money, refunds, declined transactions or anything that is not a transaction.\n" +
                "- merchant: short readable shop name, without suburb or state (e.g. \"Hill Station Cafe\").\n" +
                "- amount: the amount in dollars as a number (e.g. 4.5).\n" +
                $"- category: exactly one of {string.Join(", ", Categories.All)}.",
                TimeSpan.FromSeconds(6), maxTokens: 768, ct: ct);

            if (GroqClient.ExtractJson(answer) is { } json)
            {
                var expense = json.TryGetProperty("expense", out var e) && e.ValueKind == JsonValueKind.True;
                var merchant = Str(json, "merchant");
                object? amount = json.TryGetProperty("amount", out var am) && am.ValueKind is JsonValueKind.Number or JsonValueKind.String ? am : null;
                return new ParsedNotification(expense, merchant, amount, Categories.Normalize(Str(json, "category")), "ai");
            }
            logger.LogWarning("[wallet] AI answer without JSON, using regex fallback");
        }

        // Fallback: first dollar amount, merchant after " at ", skip obvious non-expenses
        var amountMatch = DollarAmount().Match(text);
        var notExpense = NotExpense().IsMatch(text);
        var merchantMatch = MerchantAfterAt().Match(text);
        return new ParsedNotification(
            amountMatch.Success && !notExpense,
            merchantMatch.Success ? merchantMatch.Groups[1].Value.Trim() : null,
            amountMatch.Success ? amountMatch.Groups[1].Value : null,
            null,
            "regex");
    }

    /// <summary>String value of a JSON property (numbers as their raw text), or null.</summary>
    private static string? Str(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var v)
            ? v.ValueKind switch
            {
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number => v.GetRawText(),
                _ => null,
            }
            : null;

    [GeneratedRegex(@"^Bearer\s+", RegexOptions.IgnoreCase)]
    private static partial Regex BearerPrefix();

    [GeneratedRegex(@"\$\s?([\d,]+(?:\.\d{1,2})?)")]
    private static partial Regex DollarAmount();

    [GeneratedRegex("(received|deposit|refund|declined|credited|incoming|paid you|sent you)", RegexOptions.IgnoreCase)]
    private static partial Regex NotExpense();

    [GeneratedRegex(@"\bat\s+(.+?)(?:\.\s|\.$|\s—|$)", RegexOptions.IgnoreCase)]
    private static partial Regex MerchantAfterAt();
}
