using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ExpenseTracker.Api.Services;

public interface IAiClient
{
    bool IsConfigured { get; }

    /// <summary>Sends a text prompt; returns the answer without any &lt;think&gt; block, or null on failure/timeout.</summary>
    Task<string?> ChatAsync(string prompt, TimeSpan timeout, int maxTokens = 512, CancellationToken ct = default);

    /// <summary>Sends a prompt with an image (data URL); returns the answer or throws on failure.</summary>
    Task<string> VisionAsync(string prompt, string imageDataUrl, CancellationToken ct = default);
}

/// <summary>Groq's OpenAI-compatible chat completions API.</summary>
public partial class GroqClient(HttpClient http, IConfiguration config, ILogger<GroqClient> logger) : IAiClient
{
    private const string DefaultModel = "qwen/qwen3.8-27b";

    private string? ApiKey => config["GROQ_API_KEY"];
    private string VisionModel => config["GROQ_MODEL"] is { Length: > 0 } m ? m : DefaultModel;
    private string TextModel => config["GROQ_TEXT_MODEL"] is { Length: > 0 } m ? m : VisionModel;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);

    public async Task<string?> ChatAsync(string prompt, TimeSpan timeout, int maxTokens = 512, CancellationToken ct = default)
    {
        if (!IsConfigured) return null;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            var body = new JsonObject
            {
                ["model"] = TextModel,
                ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = prompt }),
                ["temperature"] = 0,
                ["max_tokens"] = maxTokens,
            };
            return await SendAsync(body, cts.Token);
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or JsonException)
        {
            logger.LogWarning(ex, "Groq chat request failed");
            return null;
        }
    }

    public async Task<string> VisionAsync(string prompt, string imageDataUrl, CancellationToken ct = default)
    {
        if (!IsConfigured) throw new InvalidOperationException("GROQ_API_KEY is not set");
        var body = new JsonObject
        {
            ["model"] = VisionModel,
            ["messages"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["content"] = new JsonArray(
                    new JsonObject { ["type"] = "text", ["text"] = prompt },
                    new JsonObject { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = imageDataUrl } }),
            }),
            ["max_tokens"] = 1024,
        };
        return await SendAsync(body, ct);
    }

    private async Task<string> SendAsync(JsonObject body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions")
        {
            Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ApiKey);

        using var response = await http.SendAsync(request, ct);
        var json = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Groq returned {(int)response.StatusCode}: {json}");

        using var doc = JsonDocument.Parse(json);
        var content = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString() ?? "";
        return StripThink(content);
    }

    /// <summary>Qwen may prepend a &lt;think&gt; block; drop it before reading the answer.</summary>
    public static string StripThink(string text) => ThinkBlock().Replace(text, "").Trim();

    /// <summary>First {...} object in a model answer, or null.</summary>
    public static JsonElement? ExtractJson(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        var match = JsonObjectPattern().Match(text);
        if (!match.Success) return null;
        try
        {
            using var doc = JsonDocument.Parse(match.Value);
            return doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"<think>[\s\S]*?</think>")]
    private static partial Regex ThinkBlock();

    [GeneratedRegex(@"\{[\s\S]*\}")]
    private static partial Regex JsonObjectPattern();
}
