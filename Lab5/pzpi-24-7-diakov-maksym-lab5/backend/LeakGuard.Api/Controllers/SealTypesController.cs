using LeakGuard.Api.Contracts;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LeakGuard.Api.Controllers;

[ApiController]
[Route("api/seal-types")]
public class SealTypesController(
    LeakGuardDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var seals = await db.SealTypes
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new SealTypeResponse(
                x.Id,
                x.Name,
                x.Material,
                x.Description))
            .ToListAsync(ct);

        return Ok(seals);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id, CancellationToken ct)
    {
        var seal = await db.SealTypes
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        return seal is null
            ? NotFound()
            : Ok(ToResponse(seal));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        SealTypeRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Material))
            return BadRequest(new
            {
                message = "Name and material are required."
            });

        var seal = new SealType
        {
            Name = request.Name.Trim(),
            Material = request.Material.Trim(),
            Description = request.Description?.Trim()
        };

        db.SealTypes.Add(seal);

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
                message = "Seal type already exists."
            });
        }

        return CreatedAtAction(
            nameof(GetById),
            new { id = seal.Id },
            ToResponse(seal));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id, SealTypeRequest request, CancellationToken ct)
    {
        var seal = await db.SealTypes.FindAsync(
            new object[] { id }, ct);

        if (seal is null)
            return NotFound();

        if (string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Material))
            return BadRequest(new
            {
                message = "Name and material are required."
            });

        seal.Name = request.Name.Trim();
        seal.Material = request.Material.Trim();
        seal.Description = request.Description?.Trim();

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
                message = "Seal type already exists."
            });
        }

        return Ok(ToResponse(seal));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id, CancellationToken ct)
    {
        var seal = await db.SealTypes.FindAsync(
            new object[] { id }, ct);

        if (seal is null)
            return NotFound();

        db.SealTypes.Remove(seal);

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
                message = "Seal type has existing test records."
            });
        }

        return NoContent();
    }

    private static SealTypeResponse ToResponse(SealType seal)
        => new(
            seal.Id,
            seal.Name,
            seal.Material,
            seal.Description);
}
