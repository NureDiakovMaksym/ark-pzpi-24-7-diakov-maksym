using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 128 * 1024);
builder.Services.AddHttpClient("backend", c => {
    c.BaseAddress = new Uri(Environment.GetEnvironmentVariable("LG_BACKEND_URL") ?? "http://127.0.0.1:5090/api/");
    c.Timeout = TimeSpan.FromSeconds(15);
});
var app = builder.Build();
string Required(string name) => Environment.GetEnvironmentVariable(name)
    ?? throw new InvalidOperationException($"Missing {name}");
var key = Required("LG_DEVICE_KEY");
var jwt = Required("LG_BACKEND_TOKEN");
var testId = Guid.Parse(Required("LG_TEST_ID"));
var startedAt = DateTimeOffset.Parse(Required("LG_STARTED_AT"));
var expiresAt = DateTimeOffset.UtcNow.AddMinutes(30);
var gate = new SemaphoreSlim(1, 1);
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "LeakGuard IoT Gateway" }));
app.MapPost("/sync", async (HttpContext ctx, IHttpClientFactory factory) => {
    if (DateTimeOffset.UtcNow >= expiresAt || !CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(ctx.Request.Headers["X-Device-Key"].ToString()), Encoding.UTF8.GetBytes(key)))
        return Results.Unauthorized();
    if (!await gate.WaitAsync(0, ctx.RequestAborted)) return Results.StatusCode(429);
    try {
        List<Sample>? samples;
        try { samples = await JsonSerializer.DeserializeAsync<List<Sample>>(ctx.Request.Body, json, ctx.RequestAborted); }
        catch (JsonException) { return Results.BadRequest(new { error = "Invalid JSON" }); }
        if (samples is null || samples.Count is < 1 or > 500) return Results.BadRequest(new { error = "Invalid sample count" });
        long previous = -1;
        for (int i = 0; i < samples.Count; i++) {
            var s = samples[i];
            if (s is null || s.SequenceNumber != i + 1 || s.ElapsedMs <= previous || s.ElapsedMs > 660000 ||
                !double.IsFinite(s.Temperature) || s.Temperature is < -40 or > 125 ||
                !double.IsFinite(s.Humidity) || s.Humidity is < 0 or > 100 ||
                startedAt.AddMilliseconds(s.ElapsedMs) > DateTimeOffset.UtcNow)
                return Results.BadRequest(new { error = "Invalid sample", index = i });
            previous = s.ElapsedMs;
        }
        var client = factory.CreateClient("backend");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwt);
        int accepted = 0;
        foreach (var s in samples) {
            using var response = await client.PostAsJsonAsync("measurements", new {
                immersionTestId = testId, sequenceNumber = s.SequenceNumber,
                temperature = s.Temperature, humidity = s.Humidity,
                waterDetected = s.WaterDetected, isSimulated = true,
                recordedAt = startedAt.AddMilliseconds(s.ElapsedMs)
            }, ctx.RequestAborted);
            if (!response.IsSuccessStatusCode) {
                app.Logger.LogWarning("Backend rejected sample {Sequence}: {Status}", s.SequenceNumber, (int)response.StatusCode);
                return Results.Json(new { error = "Backend rejected measurement", accepted, sequence = s.SequenceNumber, backendStatus = (int)response.StatusCode }, statusCode: 502);
            }
            accepted++;
        }
        app.Logger.LogInformation("Synced {Count} samples for {TestId}", accepted, testId);
        return Results.Ok(new { accepted, testId });
    } catch (HttpRequestException) { return Results.StatusCode(502); }
    catch (OperationCanceledException) { return Results.StatusCode(504); }
    finally { gate.Release(); }
});
app.Run();
record Sample([property: JsonRequired] int SequenceNumber, [property: JsonRequired] long ElapsedMs, [property: JsonRequired] double Temperature, [property: JsonRequired] double Humidity, [property: JsonRequired] bool WaterDetected);

