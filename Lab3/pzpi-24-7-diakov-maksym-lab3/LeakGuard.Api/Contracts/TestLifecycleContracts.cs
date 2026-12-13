using System.ComponentModel.DataAnnotations;

namespace LeakGuard.Api.Contracts;

public record FinishTestRequest(
    [StringLength(2000)] string? Notes
);

public record CancelTestRequest(
    [Required, StringLength(1000)] string Reason
);

public record TestSummaryResponse(
    Guid TestId,
    int MeasurementCount,
    int LeakSignals,
    int HumidityViolations,
    double? AverageTemperature,
    double? AverageHumidity,
    double? MaxHumidity,
    bool HasViolation
);
