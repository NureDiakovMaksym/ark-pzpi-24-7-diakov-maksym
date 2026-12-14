using LeakGuard.Api.Contracts;
using LeakGuard.Api.Data;
using LeakGuard.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace LeakGuard.Api.Services;

public class TestAnalysisService(LeakGuardDbContext db)
{
    public async Task<TestSummaryResponse> AnalyzeAsync(
        ImmersionTest test,
        CancellationToken ct)
    {
        var measurements = await db.Measurements
            .AsNoTracking()
            .Where(x => x.ImmersionTestId == test.Id)
            .ToListAsync(ct);

        var leaks = measurements.Count(
            x => x.WaterDetected);

        var humidityViolations = measurements.Count(
            x => x.Humidity >= test.HumidityThreshold);

        return new TestSummaryResponse(
            test.Id,
            measurements.Count,
            leaks,
            humidityViolations,
            measurements.Count == 0
                ? null
                : measurements.Average(x => x.Temperature),
            measurements.Count == 0
                ? null
                : measurements.Average(x => x.Humidity),
            measurements.Count == 0
                ? null
                : measurements.Max(x => x.Humidity),
            leaks > 0 || humidityViolations > 0);
    }
}
