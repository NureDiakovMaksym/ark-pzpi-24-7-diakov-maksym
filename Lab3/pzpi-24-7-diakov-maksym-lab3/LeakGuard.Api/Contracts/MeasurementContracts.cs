using System.ComponentModel.DataAnnotations;

namespace LeakGuard.Api.Contracts;

public record CreateMeasurementRequest(
    Guid ImmersionTestId,

    [Range(0, long.MaxValue)]
    long SequenceNumber,

    [Range(-40, 125)]
    double Temperature,

    [Range(0, 100)]
    double Humidity,

    bool WaterDetected,

    bool IsSimulated,

    DateTimeOffset RecordedAt
);

public record MeasurementResponse(
    Guid Id,
    Guid ImmersionTestId,
    long SequenceNumber,
    double Temperature,
    double Humidity,
    bool WaterDetected,
    bool IsSimulated,
    DateTime RecordedAt,
    DateTime ReceivedAt
);
