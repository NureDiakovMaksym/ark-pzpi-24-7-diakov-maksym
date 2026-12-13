using LeakGuard.Api.Contracts;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LeakGuard.Api.Controllers;

[ApiController]
[Route("api/containers")]
public class ContainersController(
    LeakGuardDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<ContainerResponse>>> GetAll(
        CancellationToken ct)
    {
        var containers = await db.Containers
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => new ContainerResponse(
                x.Id,
                x.SerialNumber,
                x.Name,
                x.Description,
                x.Status,
                x.CreatedAt))
            .ToListAsync(ct);

        return Ok(containers);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ContainerResponse>> GetById(
        Guid id,
        CancellationToken ct)
    {
        var container = await db.Containers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (container is null)
            return NotFound();

        return Ok(ToResponse(container));
    }

    [HttpPost]
    public async Task<ActionResult<ContainerResponse>> Create(
        CreateContainerRequest request,
        CancellationToken ct)
    {
        var serialNumber = request.SerialNumber.Trim();
        var name = request.Name.Trim();

        if (serialNumber.Length == 0 || name.Length == 0)
            return BadRequest(new
            {
                message = "Serial number and name are required."
            });

        var container = new Container
        {
            SerialNumber = serialNumber,
            Name = name,
            Description = request.Description?.Trim()
        };

        db.Containers.Add(container);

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
                message = "Serial number already exists."
            });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = container.Id },
            ToResponse(container));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ContainerResponse>> Update(
        Guid id,
        UpdateContainerRequest request,
        CancellationToken ct)
    {
        var container = await db.Containers
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (container is null)
            return NotFound();

        var serialNumber = request.SerialNumber.Trim();
        var name = request.Name.Trim();

        if (serialNumber.Length == 0 || name.Length == 0)
            return BadRequest(new
            {
                message = "Serial number and name are required."
            });

        container.SerialNumber = serialNumber;
        container.Name = name;
        container.Description = request.Description?.Trim();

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
                message = "Serial number already exists."
            });
        }

        return Ok(ToResponse(container));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken ct)
    {
        var container = await db.Containers
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (container is null)
            return NotFound();

        var hasTests = await db.ImmersionTests
            .AnyAsync(x => x.ContainerId == id, ct);

        if (hasTests)
            return Conflict(new
            {
                message = "Container has existing test records."
            });

        db.Containers.Remove(container);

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
                message = "Container has existing test records."
            });
        }

        return NoContent();
    }

    private static ContainerResponse ToResponse(Container container)
    {
        return new ContainerResponse(
            container.Id,
            container.SerialNumber,
            container.Name,
            container.Description,
            container.Status,
            container.CreatedAt);
    }
}