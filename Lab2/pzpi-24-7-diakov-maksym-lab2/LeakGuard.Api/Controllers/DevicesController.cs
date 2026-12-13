using LeakGuard.Api.Contracts;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LeakGuard.Api.Controllers;

[ApiController]
[Route("api/devices")]
public class DevicesController(
    LeakGuardDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var devices = await db.Devices
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new DeviceResponse(
                x.Id,
                x.SerialNumber,
                x.Name,
                x.IsActive,
                x.LastSeenAt,
                x.CreatedAt))
            .ToListAsync(ct);

        return Ok(devices);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id, CancellationToken ct)
    {
        var device = await db.Devices
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        return device is null
            ? NotFound()
            : Ok(ToResponse(device));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        DeviceRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.SerialNumber) ||
            string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new
            {
                message = "Serial number and name are required."
            });

        var device = new Device
        {
            SerialNumber = request.SerialNumber.Trim(),
            Name = request.Name.Trim(),
            IsActive = request.IsActive
        };

        db.Devices.Add(device);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            return Conflict(new
            {
                message = "Device serial number already exists."
            });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = device.Id },
            ToResponse(device));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id, DeviceRequest request, CancellationToken ct)
    {
        var device = await db.Devices.FindAsync(
            new object[] { id }, ct);

        if (device is null)
            return NotFound();

        if (string.IsNullOrWhiteSpace(request.SerialNumber) ||
            string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new
            {
                message = "Serial number and name are required."
            });

        device.SerialNumber = request.SerialNumber.Trim();
        device.Name = request.Name.Trim();
        device.IsActive = request.IsActive;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (
            ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            return Conflict(new
            {
                message = "Device serial number already exists."
            });
        }

        return Ok(ToResponse(device));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id, CancellationToken ct)
    {
        var device = await db.Devices.FindAsync(
            new object[] { id }, ct);

        if (device is null)
            return NotFound();

        db.Devices.Remove(device);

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
                message = "Device has existing test records."
            });
        }

        return NoContent();
    }

    private static DeviceResponse ToResponse(Device device)
        => new(
            device.Id,
            device.SerialNumber,
            device.Name,
            device.IsActive,
            device.LastSeenAt,
            device.CreatedAt);
}
