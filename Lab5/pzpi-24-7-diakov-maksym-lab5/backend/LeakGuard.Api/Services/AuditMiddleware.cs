using System.Security.Claims;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;

namespace LeakGuard.Api.Services;

public class AuditMiddleware(
    RequestDelegate next,
    ILogger<AuditMiddleware> logger)
{
    public async Task InvokeAsync(
        HttpContext context,
        LeakGuardDbContext db)
    {
        await next(context);

        var method = context.Request.Method;
        var path = context.Request.Path.Value ?? "";

        if (context.Response.StatusCode < 200 ||
            context.Response.StatusCode >= 300)
            return;

        if (method != "POST" &&
            method != "PUT" &&
            method != "DELETE")
            return;

        if (context.User.Identity?.IsAuthenticated != true)
            return;

        if (!path.StartsWith("/api/") ||
            path.StartsWith("/api/auth") ||
            path.StartsWith("/api/measurements") ||
            path.StartsWith("/api/settings"))
            return;

        Guid.TryParse(
            context.User.FindFirstValue(
                ClaimTypes.NameIdentifier),
            out var userId);

        var segments = path.Split(
            '/',
            StringSplitOptions.RemoveEmptyEntries);

        try
        {
            db.ChangeTracker.Clear();

            db.AuditLogs.Add(new AuditLog
            {
                UserId = userId,
                Action = $"{method} {path}",
                EntityType = segments.Length > 1
                    ? segments[1]
                    : "Unknown",
                EntityId = segments.Length > 2
                    ? segments[2]
                    : null,
                Details =
                    $"HTTP {context.Response.StatusCode}"
            });

            await db.SaveChangesAsync(
                context.RequestAborted);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Failed to write audit event.");
        }
    }
}
