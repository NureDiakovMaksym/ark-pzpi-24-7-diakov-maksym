using System.Security.Claims;
using LeakGuard.Api.Contracts;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeakGuard.Api.Controllers;

[ApiController]
[Route("api/settings")]
public class SettingsController(
    LeakGuardDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var settings = await db.SystemSettings
            .AsNoTracking()
            .SingleAsync(x => x.Id == 1, ct);

        return Ok(settings);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut]
    public async Task<IActionResult> Update(
        UpdateSettingsRequest request,
        CancellationToken ct)
    {
        if (!double.IsFinite(request.DefaultHumidityThreshold))
            return BadRequest();

        var settings = await db.SystemSettings
            .SingleAsync(x => x.Id == 1, ct);

        var oldThreshold = settings.DefaultHumidityThreshold;
        var oldDuration = settings.DefaultTestDurationSeconds;

        settings.DefaultHumidityThreshold =
            request.DefaultHumidityThreshold;

        settings.DefaultTestDurationSeconds =
            request.DefaultTestDurationSeconds;

        settings.UpdatedAt = DateTime.UtcNow;

        Guid.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId);

        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = "SettingsUpdated",
            EntityType = "SystemSettings",
            EntityId = "1",
            Details =
                $"Humidity: {oldThreshold} -> " +
                $"{settings.DefaultHumidityThreshold}; " +
                $"Duration: {oldDuration} -> " +
                $"{settings.DefaultTestDurationSeconds}"
        });

        await db.SaveChangesAsync(ct);

        return Ok(settings);
    }
}
