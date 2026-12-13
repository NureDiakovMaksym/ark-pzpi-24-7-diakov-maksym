using LeakGuard.Api.Data;
using LeakGuard.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeakGuard.Api.Controllers;

[ApiController]
[Route("api/tests")]
public class ReportsController(
    LeakGuardDbContext db,
    TestAnalysisService analysis,
    ReportService reports) : ControllerBase
{
    [HttpGet("{id:guid}/report")]
    public async Task<IActionResult> GetReport(
        Guid id,
        CancellationToken ct)
    {
        var test = await db.ImmersionTests
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (test is null)
            return NotFound();

        var summary = await analysis.AnalyzeAsync(test, ct);

        var measurementIds = await db.Measurements
            .Where(x => x.ImmersionTestId == id)
            .OrderBy(x => x.SequenceNumber)
            .Select(x => x.Id)
            .ToListAsync(ct);

        return Ok(new
        {
            testId = id,
            generatedAt = DateTime.UtcNow,
            generationMode = "deterministic",
            report = reports.Generate(test, summary),
            summary,
            measurementIds
        });
    }
}
