using LeakGuard.Api.Contracts;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LeakGuard.Api.Controllers;

[ApiController]
[Route("api/measurements")]
public class MeasurementsController(
    LeakGuardDbContext db) : ControllerBase
{
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken ct)
    {
        var measurement = await db.Measurements
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        return measurement is null
            ? NotFound()
            : Ok(ToResponse(measurement));
    }

    [HttpGet("test/{testId:guid}")]
    public async Task<IActionResult> GetByTest(
        Guid testId,
        [FromQuery] int limit = 100,
        [FromQuery] int offset = 0,
        CancellationToken ct = default)
    {
        if (limit < 1 || limit > 1000 || offset < 0)
            return BadRequest(new
            {
                message = "Invalid pagination parameters."
            });

        if (!await db.ImmersionTests.AnyAsync(
                x => x.Id == testId, ct))
            return NotFound(new
            {
                message = "Immersion test does not exist."
            });

        var measurements = await db.Measurements
            .AsNoTracking()
            .Where(x => x.ImmersionTestId == testId)
            .OrderBy(x => x.SequenceNumber)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(ct);

        return Ok(measurements.Select(ToResponse));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateMeasurementRequest request,
        CancellationToken ct)
    {
        if (!double.IsFinite(request.Temperature) ||
            !double.IsFinite(request.Humidity))
            return BadRequest(new
            {
                message = "Invalid sensor values."
            });

        if (request.RecordedAt == default ||
            request.RecordedAt > DateTimeOffset.UtcNow.AddMinutes(5))
            return BadRequest(new
            {
                message = "Invalid measurement timestamp."
            });

        await using var tx =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, ct);

        var test = await db.ImmersionTests
            .Include(x => x.Device)
            .FirstOrDefaultAsync(
                x => x.Id == request.ImmersionTestId, ct);

        if (test is null)
            return NotFound(new
            {
                message = "Immersion test does not exist."
            });

        if (!test.Device.IsActive)
            return Conflict(new
            {
                message = "Device is inactive."
            });

        if (test.Status != TestStatus.Running)
            return Conflict(new
            {
                message = "Test no longer accepts measurements."
            });

        var existing = await db.Measurements
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                x.ImmersionTestId == request.ImmersionTestId &&
                x.SequenceNumber == request.SequenceNumber, ct);

        if (existing is not null)
            return ResolveDuplicate(existing, request);

        var measurement = new Measurement
        {
            ImmersionTestId = request.ImmersionTestId,
            SequenceNumber = request.SequenceNumber,
            Temperature = request.Temperature,
            Humidity = request.Humidity,
            WaterDetected = request.WaterDetected,
            IsSimulated = request.IsSimulated,
            RecordedAt = request.RecordedAt.UtcDateTime,
            ReceivedAt = DateTime.UtcNow
        };

        test.Device.LastSeenAt = DateTime.UtcNow;

        db.Measurements.Add(measurement);

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();

            existing = await db.Measurements
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.ImmersionTestId == request.ImmersionTestId &&
                    x.SequenceNumber == request.SequenceNumber, ct);

            if (existing is null)
                return Conflict();

            return ResolveDuplicate(existing, request);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ForeignKeyViolation
            })
        {
            return Conflict(new
            {
                message = "Referenced test no longer exists."
            });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = measurement.Id },
            ToResponse(measurement));
    }

    private IActionResult ResolveDuplicate(
        Measurement existing,
        CreateMeasurementRequest request)
    {
        var samePayload =
            existing.Temperature == request.Temperature &&
            existing.Humidity == request.Humidity &&
            existing.WaterDetected == request.WaterDetected &&
            existing.IsSimulated == request.IsSimulated &&
            existing.RecordedAt.Ticks / 10 ==
                request.RecordedAt.UtcDateTime.Ticks / 10;

        if (!samePayload)
            return Conflict(new
            {
                message = "Sequence number already exists with different data."
            });

        return Ok(ToResponse(existing));
    }

    private static MeasurementResponse ToResponse(
        Measurement measurement)
        => new(
            measurement.Id,
            measurement.ImmersionTestId,
            measurement.SequenceNumber,
            measurement.Temperature,
            measurement.Humidity,
            measurement.WaterDetected,
            measurement.IsSimulated,
            measurement.RecordedAt,
            measurement.ReceivedAt);
}


