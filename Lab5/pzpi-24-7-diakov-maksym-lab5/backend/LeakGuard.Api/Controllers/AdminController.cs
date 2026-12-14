using System.Security.Claims;
using LeakGuard.Api.Contracts;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeakGuard.Api.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin")]
public class AdminController(
    LeakGuardDbContext db) : ControllerBase
{
    [HttpGet("users")]
    public async Task<IActionResult> GetUsers(CancellationToken ct)
    {
        var users = await db.Users
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Email,
                x.Role,
                x.IsActive,
                x.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(users);
    }

    [HttpPut("users/{id:guid}/access")]
    public async Task<IActionResult> UpdateAccess(
        Guid id,
        UpdateUserAccessRequest request,
        CancellationToken ct)
    {
        if (!Enum.IsDefined(request.Role))
            return BadRequest(new { message = "Invalid role." });

        var currentUserId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (Guid.TryParse(currentUserId, out var adminId) &&
            adminId == id)
            return Conflict(new
            {
                message = "You cannot modify your own access."
            });

        var user = await db.Users.FindAsync(
            new object[] { id }, ct);

        if (user is null)
            return NotFound();

        user.Role = request.Role;
        user.IsActive = request.IsActive;

        await db.SaveChangesAsync(ct);

        return Ok(new
        {
            user.Id,
            user.Name,
            user.Email,
            user.Role,
            user.IsActive
        });
    }

    [HttpGet("stats")]
    public async Task<IActionResult> GetStats(CancellationToken ct)
    {
        return Ok(new
        {
            users = await db.Users.CountAsync(ct),

            activeUsers = await db.Users
                .CountAsync(x => x.IsActive, ct),

            containers = await db.Containers.CountAsync(ct),

            quarantinedContainers = await db.Containers
                .CountAsync(x =>
                    x.Status == ContainerStatus.Quarantined, ct),

            devices = await db.Devices.CountAsync(ct),

            tests = await db.ImmersionTests.CountAsync(ct),

            measurements = await db.Measurements.CountAsync(ct),

            leakSignals = await db.Measurements
                .CountAsync(x => x.WaterDetected, ct)
        });
    }
}
