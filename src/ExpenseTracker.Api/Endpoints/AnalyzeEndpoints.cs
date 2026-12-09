using System.Globalization;
using System.Text.Json;
using ExpenseTracker.Api.Domain;
using ExpenseTracker.Api.Services;

namespace ExpenseTracker.Api.Endpoints;

public record AnalysisResult(string Category, decimal Price, DateOnly Date);

public static class AnalyzeEndpoints
{
    public static void MapAnalyzeEndpoints(this IEndpointRouteBuilder app)
    {
        // Receipt / payment screenshot → category, total and date, extracted by the vision model
        app.MapPost("/api/analyze", async (IFormFile? image, IAiClient ai, BrisbaneClock clock, ILoggerFactory loggers, CancellationToken ct) =>
        {
            var logger = loggers.CreateLogger("Analyze");
            if (!ai.IsConfigured) return Results.Json(new { error = "GROQ_API_KEY is not set" }, statusCode: 500);
            if (image is null || image.Length == 0) return Results.BadRequest(new { error = "No image provided" });

            var today = clock.Today;
            try
            {
                using var ms = new MemoryStream();
                await image.CopyToAsync(ms, ct);
                var dataUrl = $"data:{(string.IsNullOrEmpty(image.ContentType) ? "image/jpeg" : image.ContentType)};base64,{Convert.ToBase64String(ms.ToArray())}";

                var prompt =
                    "You are an expense receipt analyzer.\n" +
                    "Given an image of a receipt, invoice, payment screenshot or similar, extract:\n" +
                    $"- category: the type of expense, one of {string.Join(", ", Categories.All)}\n" +
                    "- price: the TOTAL amount paid as a number (no currency symbol). Use AUD.\n" +
                    $"- date: the date of the expense in \"yyyy-MM-dd\" format. If not visible, use today's date: {today:yyyy-MM-dd}.\n\n" +
                    "Respond ONLY with a valid JSON object like:\n" +
                    "{\"category\": \"Groceries\", \"price\": 45.80, \"date\": \"2026-04-12\"}";

                var answer = await ai.VisionAsync(prompt, dataUrl, ct);
                if (GroqClient.ExtractJson(answer) is not { } json)
                    return Results.Json(new { error = "Could not parse response from AI" }, statusCode: 500);

                var category = json.TryGetProperty("category", out var c) && c.ValueKind == JsonValueKind.String
                    ? c.GetString()! : "Other";
                var price = json.TryGetProperty("price", out var p) ? AmountParser.Parse(p) ?? 0 : 0;
                var date = json.TryGetProperty("date", out var d) && d.ValueKind == JsonValueKind.String
                    && DateOnly.TryParseExact(d.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                    ? parsed : today;

                return Results.Ok(new AnalysisResult(category, price, date));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "[analyze] failed");
                return Results.Json(new { error = ex.Message }, statusCode: 500);
            }
        }).DisableAntiforgery();
    }
}
