using System.Data;
using System.Security.Claims;
using LeakGuard.Api.Contracts;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;
using LeakGuard.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LeakGuard.Api.Controllers;

[ApiController]
[Route("api/tests")]
public class TestLifecycleController(
    LeakGuardDbContext db,
    TestAnalysisService analysis) : ControllerBase
{
    private bool CanManage(ImmersionTest test)
    {
        return User.IsInRole("Admin") ||
            User.FindFirstValue(ClaimTypes.NameIdentifier)
                == test.OperatorId.ToString();
    }

    [HttpPost("{id:guid}/start")]
    public async Task<IActionResult> Start(
        Guid id, CancellationToken ct)
    {
        await using var tx =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        try
        {
            var test = await db.ImmersionTests
                .Include(x => x.Container)
                .Include(x => x.Device)
                .FirstOrDefaultAsync(x => x.Id == id, ct);

            if (test is null)
                return NotFound();

            if (!CanManage(test))
                return Forbid();

            if (test.Status != TestStatus.Planned)
                return Conflict(new
                {
                    message = "Only planned tests can be started."
                });

            if (!test.Device.IsActive)
                return Conflict(new
                {
                    message = "Device is inactive."
                });

            if (test.Container.Status == ContainerStatus.UnderTest)
                return Conflict(new
                {
                    message = "Container is already under test."
                });

            if (await db.ImmersionTests.AnyAsync(
                    x => x.Status == TestStatus.Running &&
                    (x.ContainerId == test.ContainerId ||
                     x.DeviceId == test.DeviceId), ct))
                return Conflict(new
                {
                    message = "Container or device is already in use."
                });

            if (test.Container.Status == ContainerStatus.Quarantined)
            {
                if (!test.PreviousTestId.HasValue)
                    return Conflict(new
                    {
                        message = "Quarantined container requires a retest."
                    });

                var previous = await db.ImmersionTests
                    .FirstOrDefaultAsync(
                        x => x.Id == test.PreviousTestId.Value, ct);

                if (previous is null ||
                    previous.ContainerId != test.ContainerId ||
                    previous.Status != TestStatus.Failed)
                    return Conflict(new
                    {
                        message = "Invalid previous failed test."
                    });

                var latestFailedId = await db.ImmersionTests
                    .Where(x =>
                        x.ContainerId == test.ContainerId &&
                        x.Status == TestStatus.Failed)
                    .OrderByDescending(x => x.FinishedAt)
                    .Select(x => (Guid?)x.Id)
                    .FirstOrDefaultAsync(ct);

                if (latestFailedId != previous.Id)
                    return Conflict(new
                    {
                        message = "Retest must reference the latest failure."
                    });
            }

            test.Status = TestStatus.Running;
            test.StartedAt = DateTime.UtcNow;
            test.Container.Status = ContainerStatus.UnderTest;

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return Ok(new
            {
                test.Id,
                test.Status,
                test.StartedAt,
                containerStatus = test.Container.Status
            });
        }
        catch (Exception ex) when (IsConcurrentConflict(ex))
        {
            return Conflict(new
            {
                message = "Concurrent operation. Retry the request."
            });
        }
    }

    [HttpPost("{id:guid}/finish")]
    public async Task<IActionResult> Finish(
        Guid id,
        FinishTestRequest request,
        CancellationToken ct)
    {
        await using var tx =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        try
        {
            var test = await db.ImmersionTests
                .Include(x => x.Container)
                .FirstOrDefaultAsync(x => x.Id == id, ct);

            if (test is null)
                return NotFound();

            if (!CanManage(test))
                return Forbid();

            if (test.Status != TestStatus.Running ||
                test.StartedAt is null)
                return Conflict(new
                {
                    message = "Only running tests can be finished."
                });

            var summary = await analysis.AnalyzeAsync(test, ct);

            if (summary.MeasurementCount == 0)
                return Conflict(new
                {
                    message = "Test has no measurements."
                });

            var now = DateTime.UtcNow;

            var elapsed = now - test.StartedAt.Value;

            if (!summary.HasViolation &&
                elapsed.TotalSeconds < test.PlannedDurationSeconds)
                return Conflict(new
                {
                    message = "Planned test duration has not elapsed."
                });

            var timestamps = await db.Measurements
                .Where(x => x.ImmersionTestId == id)
                .OrderBy(x => x.SequenceNumber)
                .Select(x => new
                {
                    x.SequenceNumber,
                    x.RecordedAt
                })
                .ToListAsync(ct);

            var complete = timestamps[0].SequenceNumber == 1;

            for (var i = 0; i < timestamps.Count; i++)
            {
                if (timestamps[i].SequenceNumber != i + 1 ||
                    timestamps[i].RecordedAt < test.StartedAt.Value ||
                    timestamps[i].RecordedAt > now)
                    complete = false;

                if (i > 0 &&
                    timestamps[i].RecordedAt < timestamps[i - 1].RecordedAt)
                    complete = false;
            }

            if (!summary.HasViolation && !complete)
                return Conflict(new
                {
                    message = "Measurement sequence is incomplete or invalid."
                });

            if (!summary.HasViolation &&
                (timestamps[^1].RecordedAt - test.StartedAt.Value)
                    .TotalSeconds < test.PlannedDurationSeconds)
                return Conflict(new
                {
                    message = "Telemetry does not cover the planned duration."
                });

            test.FinishedAt = now;

            if (!string.IsNullOrWhiteSpace(request.Notes))
                test.Notes = request.Notes.Trim();

            if (summary.HasViolation)
            {
                test.Status = TestStatus.Failed;
                test.Container.Status = ContainerStatus.Quarantined;
            }
            else
            {
                test.Status = TestStatus.Passed;

                test.Container.Status =
                    test.PreviousTestId.HasValue
                        ? ContainerStatus.Quarantined
                        : ContainerStatus.Available;
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return Ok(new
            {
                test.Id,
                test.Status,
                test.FinishedAt,
                containerStatus = test.Container.Status,
                summary
            });
        }
        catch (Exception ex) when (IsConcurrentConflict(ex))
        {
            return Conflict(new
            {
                message = "Concurrent operation. Retry the request."
            });
        }
    }

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(
        Guid id,
        CancelTestRequest request,
        CancellationToken ct)
    {
        await using var tx =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        try
        {
            var test = await db.ImmersionTests
                .Include(x => x.Container)
                .FirstOrDefaultAsync(x => x.Id == id, ct);

            if (test is null)
                return NotFound();

            if (!CanManage(test))
                return Forbid();

            if (test.Status != TestStatus.Planned &&
                test.Status != TestStatus.Running)
                return Conflict(new
                {
                    message = "Test cannot be cancelled."
                });

            if (test.Status == TestStatus.Running)
            {
                var summary = await analysis.AnalyzeAsync(test, ct);

                test.Container.Status =
                    test.PreviousTestId.HasValue ||
                    summary.HasViolation
                        ? ContainerStatus.Quarantined
                        : ContainerStatus.Available;
            }

            test.Status = TestStatus.Cancelled;
            test.FinishedAt = DateTime.UtcNow;
            test.Notes = request.Reason.Trim();

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return Ok(new
            {
                test.Id,
                test.Status,
                containerStatus = test.Container.Status
            });
        }
        catch (Exception ex) when (IsConcurrentConflict(ex))
        {
            return Conflict(new
            {
                message = "Concurrent operation. Retry the request."
            });
        }
    }

    [HttpGet("{id:guid}/summary")]
    public async Task<IActionResult> Summary(
        Guid id, CancellationToken ct)
    {
        var test = await db.ImmersionTests
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (test is null)
            return NotFound();

        return Ok(await analysis.AnalyzeAsync(test, ct));
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/approve-retest")]
    public async Task<IActionResult> ApproveRetest(
        Guid id, CancellationToken ct)
    {
        await using var tx =
            await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

        try
        {
            var test = await db.ImmersionTests
                .Include(x => x.Container)
                .FirstOrDefaultAsync(x => x.Id == id, ct);

            if (test is null)
                return NotFound();

            if (test.Status != TestStatus.Passed ||
                !test.PreviousTestId.HasValue ||
                test.Container.Status != ContainerStatus.Quarantined)
                return Conflict(new
                {
                    message = "Successful retest is required."
                });

            var latestTestId = await db.ImmersionTests
                .Where(x =>
                    x.ContainerId == test.ContainerId &&
                    x.FinishedAt != null)
                .OrderByDescending(x => x.FinishedAt)
                .Select(x => x.Id)
                .FirstOrDefaultAsync(ct);

            if (latestTestId != id ||
                await db.ImmersionTests.AnyAsync(x =>
                    x.ContainerId == test.ContainerId &&
                    x.Status == TestStatus.Running, ct))
                return Conflict(new
                {
                    message = "Retest is no longer the latest result."
                });

            test.Container.Status = ContainerStatus.Available;

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return Ok(new
            {
                test.Id,
                containerId = test.ContainerId,
                containerStatus = test.Container.Status
            });
        }
        catch (Exception ex) when (IsConcurrentConflict(ex))
        {
            return Conflict(new
            {
                message = "Concurrent operation. Retry the request."
            });
        }
    }

    private static bool IsConcurrentConflict(Exception ex)
    {
        var postgres = ex as PostgresException
            ?? ex.InnerException as PostgresException;

        return postgres?.SqlState ==
            PostgresErrorCodes.SerializationFailure;
    }
}
