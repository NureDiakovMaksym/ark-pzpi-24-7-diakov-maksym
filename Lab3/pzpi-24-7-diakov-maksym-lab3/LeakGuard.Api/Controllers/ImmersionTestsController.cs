using System.Security.Claims;
using LeakGuard.Api.Contracts;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LeakGuard.Api.Controllers;

[ApiController]
[Route("api/tests")]
public class ImmersionTestsController(
    LeakGuardDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(
        CancellationToken ct)
    {
        var tests = await db.ImmersionTests
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

        return Ok(tests.Select(ToResponse));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id, CancellationToken ct)
    {
        var test = await db.ImmersionTests
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        return test is null
            ? NotFound()
            : Ok(ToResponse(test));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        ImmersionTestRequest request,
        CancellationToken ct)
    {
        if (!User.IsInRole("Admin") &&
            User.FindFirstValue(ClaimTypes.NameIdentifier)
                != request.OperatorId.ToString())
            return Forbid();
        var error = await ValidateReferences(
            request, null, ct);

        if (error is not null)
            return BadRequest(new { message = error });

        var test = new ImmersionTest();

        ApplyRequest(test, request);

        db.ImmersionTests.Add(test);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ForeignKeyViolation
            })
        {
            return Conflict(new
            {
                message = "A referenced record no longer exists."
            });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = test.Id },
            ToResponse(test));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        ImmersionTestRequest request,
        CancellationToken ct)
    {
        var test = await db.ImmersionTests.FindAsync(
            new object[] { id }, ct);

        if (test is null)
            return NotFound();

        if (!User.IsInRole("Admin") &&
            User.FindFirstValue(ClaimTypes.NameIdentifier)
                != test.OperatorId.ToString())
            return Forbid();
        if (test.Status != TestStatus.Planned ||
            await db.Measurements.AnyAsync(
                x => x.ImmersionTestId == id, ct))
            return Conflict(new
            {
                message = "Only planned tests without measurements can be edited."
            });

        if (!User.IsInRole("Admin") &&
            User.FindFirstValue(ClaimTypes.NameIdentifier)
                != request.OperatorId.ToString())
            return Forbid();
        var error = await ValidateReferences(
            request, id, ct);

        if (error is not null)
            return BadRequest(new { message = error });

        ApplyRequest(test, request);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ForeignKeyViolation
            })
        {
            return Conflict(new
            {
                message = "A referenced record no longer exists."
            });
        }

        return Ok(ToResponse(test));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id, CancellationToken ct)
    {
        var test = await db.ImmersionTests.FindAsync(
            new object[] { id }, ct);

        if (test is null)
            return NotFound();

        if (!User.IsInRole("Admin") &&
            User.FindFirstValue(ClaimTypes.NameIdentifier)
                != test.OperatorId.ToString())
            return Forbid();
        if (test.Status != TestStatus.Planned)
            return Conflict(new
            {
                message = "Only planned tests can be deleted."
            });

        db.ImmersionTests.Remove(test);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ForeignKeyViolation
            })
        {
            return Conflict(new
            {
                message = "Test has dependent records."
            });
        }

        return NoContent();
    }

    private async Task<string?> ValidateReferences(
        ImmersionTestRequest request,
        Guid? currentId,
        CancellationToken ct)
    {
        if (!await db.Containers.AnyAsync(
                x => x.Id == request.ContainerId, ct))
            return "Container does not exist.";

        if (!await db.Devices.AnyAsync(
                x => x.Id == request.DeviceId &&
                     x.IsActive, ct))
            return "Active device does not exist.";

        if (!await db.SealTypes.AnyAsync(
                x => x.Id == request.SealTypeId, ct))
            return "Seal type does not exist.";

        if (!await db.Users.AnyAsync(
                x => x.Id == request.OperatorId &&
                     x.IsActive, ct))
            return "Active operator does not exist.";

        if (!double.IsFinite(request.HumidityThreshold))
            return "Invalid humidity threshold.";

        if (request.PreviousTestId.HasValue)
        {
            var visited = new HashSet<Guid>();

            if (currentId.HasValue)
                visited.Add(currentId.Value);

            var previousId = request.PreviousTestId;

            while (previousId.HasValue)
            {
                if (!visited.Add(previousId.Value))
                    return "Circular test reference.";

                var previous = await db.ImmersionTests
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        x => x.Id == previousId.Value, ct);

                if (previous is null)
                    return "Previous test does not exist.";

                if (previous.ContainerId != request.ContainerId)
                    return "Previous test belongs to another container.";

                previousId = previous.PreviousTestId;
            }
        }

        return null;
    }

    private static void ApplyRequest(
        ImmersionTest test,
        ImmersionTestRequest request)
    {
        test.ContainerId = request.ContainerId;
        test.DeviceId = request.DeviceId;
        test.SealTypeId = request.SealTypeId;
        test.OperatorId = request.OperatorId;
        test.PreviousTestId = request.PreviousTestId;
        test.PlannedDurationSeconds =
            request.PlannedDurationSeconds;
        test.HumidityThreshold =
            request.HumidityThreshold;
        test.Notes = request.Notes?.Trim();
    }

    private static ImmersionTestResponse ToResponse(
        ImmersionTest test)
        => new(
            test.Id,
            test.ContainerId,
            test.DeviceId,
            test.SealTypeId,
            test.OperatorId,
            test.PreviousTestId,
            test.Status,
            test.PlannedDurationSeconds,
            test.HumidityThreshold,
            test.CreatedAt,
            test.StartedAt,
            test.FinishedAt,
            test.Notes);
}

