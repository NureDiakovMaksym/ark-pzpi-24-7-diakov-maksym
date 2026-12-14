using System.Net.Http.Json;
using System.Text.Json;

namespace LeakGuard.Api.Services;

public class GeminiReportService(
    HttpClient http,
    IConfiguration config,
    ILogger<GeminiReportService> logger)
{
    public async Task<string?> GenerateAsync(
        string factualReport,
        CancellationToken ct)
    {
        var key = config["Llm:ApiKey"];
        var model = config["Llm:Model"];

        if (string.IsNullOrWhiteSpace(key) ||
            string.IsNullOrWhiteSpace(model))
            return null;

        var prompt = $"""
            You are a technical assistant for LeakGuard.
            Analyze the following immersion test in Ukrainian.

            Rules:
            - Use only supplied facts.
            - Never invent measurements.
            - Explain detected violations.
            - Do not override the test status.
            - Suggest inspection or retesting if necessary.
            - Do not certify physical waterproofing.
            - Keep the response under 200 words.

            Verified data:
            {factualReport}
            """;

        var payload = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new { text = prompt }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.1,
                maxOutputTokens = 2048
            }
        };

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"v1beta/models/{Uri.EscapeDataString(model)}:generateContent");

            request.Headers.Add("x-goog-api-key", key);
            request.Content = JsonContent.Create(payload);

            using var response = await http.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Gemini returned HTTP {StatusCode}",
                    (int)response.StatusCode);

                return null;
            }

            using var document = JsonDocument.Parse(
                await response.Content.ReadAsStringAsync(ct));

            var candidates = document.RootElement
                .GetProperty("candidates");

            if (candidates.GetArrayLength() == 0)
                return null;

            var parts = candidates[0]
                .GetProperty("content")
                .GetProperty("parts");

            var texts = parts.EnumerateArray()
                .Where(x =>
                    !x.TryGetProperty("thought", out var thought) ||
                    thought.ValueKind != JsonValueKind.True)
                .Where(x => x.TryGetProperty("text", out _))
                .Select(x => x.GetProperty("text").GetString());

            var result = string.Join("\n", texts);

            return string.IsNullOrWhiteSpace(result)
                ? null
                : result;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(
                "Gemini generation failed: {ErrorType}",
                ex.GetType().Name);

            return null;
        }
    }
}
