using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RefactoringMethods.Data;
using Before = RefactoringMethods.Before;
using After = RefactoringMethods.After;

namespace RefactoringMethods.Verification;

public static class RegressionChecks
{
    private static int _passed;

    public static async Task RunAsync()
    {
        VerifyHealth();
        VerifyTimeZones();
        await VerifyLogoutAsync(false);
        await VerifyLogoutAsync(true);
        Console.WriteLine($"PASS: {_passed} перевірок.");
    }

    private static void Check(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException(description);

        _passed++;
        Console.WriteLine($"PASS | {description}");
    }

    private static void VerifyHealth()
    {
        Console.WriteLine("1. Inline Method");
        var before = (OkObjectResult)new Before.HealthController().Get();
        var after = (OkObjectResult)new After.HealthController().Get();
        var beforeJson = JsonSerializer.Serialize(before.Value);
        var afterJson = JsonSerializer.Serialize(after.Value);

        Check(before.StatusCode == 200 && after.StatusCode == 200, "HTTP 200");
        Check(beforeJson == afterJson, "JSON до/після збігається");
        using var json = JsonDocument.Parse(afterJson);
        Check(json.RootElement.GetProperty("status").GetString() == "ok" &&
              json.RootElement.GetProperty("service").GetString() == "stellora-backend",
              "Поля status та service збережено");
    }

    private static void VerifyTimeZones()
    {
        Console.WriteLine("\n2. Move Method");
        var before = new Before.IanaTimeZoneAttribute();
        var after = new After.IanaTimeZoneAttribute();
        (object? Value, bool? Expected)[] cases =
        [
            (null, true), ("UTC", true), (123, false),
            ("Invalid/Zone", false), ("", false),
            ("Europe/Prague", null), ("America/New_York", null)
        ];

        foreach (var (value, expected) in cases)
        {
            bool oldResult = before.IsValid(value);
            bool newResult = after.IsValid(value);
            Check(oldResult == newResult &&
                  newResult == After.TimeZoneRules.IsValid(value) &&
                  (expected is null || newResult == expected.Value),
                  $"{value ?? "<null>"}: {newResult}");
        }
    }

    private static async Task VerifyLogoutAsync(bool useAfter)
    {
        string variant = useAfter ? "після" : "до";
        Console.WriteLine($"\n3. Extract Class ({variant})");

        // Одна відкрита SQLite connection зберігає БД у пам'яті.
        // ExecuteUpdateAsync працює через реальний реляційний провайдер EF Core.
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(o => o.UseSqlite(connection));
        services.AddScoped<After.SessionRevocationService>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<After.SessionRevocationService>();
        await db.Database.EnsureCreatedAsync();

        Guid owner = Guid.NewGuid(), foreign = Guid.NewGuid();
        Guid active = Guid.NewGuid(), other = Guid.NewGuid(), revoked = Guid.NewGuid();
        var previous = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        db.UserSessions.AddRange(
            new UserSession { Id = active, UserId = owner },
            new UserSession { Id = other, UserId = foreign },
            new UserSession { Id = revoked, UserId = owner, RevokedAtUtc = previous });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        async Task<(int? Status, string Cache)> Logout(string? sub, string? sid)
        {
            var claims = new List<Claim>();
            if (sub is not null) claims.Add(new Claim("sub", sub));
            if (sid is not null) claims.Add(new Claim("sid", sid));

            var context = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Demo"))
                }
            };
            IActionResult result;
            if (useAfter)
            {
                var controller = new After.AuthController { ControllerContext = context };
                result = await controller.Logout(service, CancellationToken.None);
            }
            else
            {
                var controller = new Before.AuthController(db) { ControllerContext = context };
                result = await controller.Logout(CancellationToken.None);
            }

            return (((StatusCodeResult)result).StatusCode,
                context.HttpContext.Response.Headers["Cache-Control"].ToString());
        }

        async Task<DateTime?> RevokedAt(Guid id) =>
            await db.UserSessions.AsNoTracking().Where(s => s.Id == id)
                .Select(s => s.RevokedAtUtc).SingleAsync();

        var invalid = await Logout("invalid", active.ToString());
        Check(invalid == (401, "no-store"), "Невалідний sub → 401, no-store");
        var missing = await Logout(owner.ToString(), null);
        Check(missing == (401, "no-store"), "Відсутній sid → 401, no-store");
        Check(await RevokedAt(active) is null, "Некоректні claims не змінюють сесію");

        var start = DateTime.UtcNow;
        var valid = await Logout(owner.ToString(), active.ToString());
        var end = DateTime.UtcNow;
        var timestamp = await RevokedAt(active);
        Check(valid == (204, "no-store"), "Валідний запит → 204, no-store");
        Check(timestamp.HasValue && timestamp.Value >= start && timestamp.Value <= end,
            "Активна сесія отримала RevokedAtUtc");
        await Logout(owner.ToString(), active.ToString());
        Check(await RevokedAt(active) == timestamp, "Повторний logout не змінює timestamp");

        var foreignResult = await Logout(owner.ToString(), other.ToString());
        Check(foreignResult.Status == 204 && await RevokedAt(other) is null,
            "Чужа сесія не змінюється");
        var revokedResult = await Logout(owner.ToString(), revoked.ToString());
        Check(revokedResult.Status == 204 && await RevokedAt(revoked) == previous,
            "Вже відкликана сесія не змінюється");
        var absentResult = await Logout(owner.ToString(), Guid.NewGuid().ToString());
        Check(absentResult.Status == 204 && await db.UserSessions.CountAsync() == 3,
            "Відсутня сесія не створюється");
    }
}
