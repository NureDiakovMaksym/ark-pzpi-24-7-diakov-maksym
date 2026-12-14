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
    ReportService reports,
    GeminiReportService gemini) : ControllerBase
{
    [HttpGet("{id:guid}/report")]
    public async Task<IActionResult> GetReport(
        Guid id,
        [FromQuery] bool useLlm = false,
        CancellationToken ct = default)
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

        var factualReport = reports.Generate(test, summary);

        string? aiAnalysis = null;

        if (useLlm && summary.MeasurementCount > 0)
        {
            aiAnalysis = await gemini.GenerateAsync(
                factualReport, ct);
        }

        return Ok(new
        {
            testId = id,
            generatedAt = DateTime.UtcNow,

            generationMode = aiAnalysis is not null
                ? "gemini"
                : "deterministic",

            llmRequested = useLlm,

            report = factualReport,

            aiAnalysis,

            summary,

            measurementIds
        });
    }
}
