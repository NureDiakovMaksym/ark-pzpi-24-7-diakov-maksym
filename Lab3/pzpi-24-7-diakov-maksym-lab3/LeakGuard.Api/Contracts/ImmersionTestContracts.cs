using System.ComponentModel.DataAnnotations;
using LeakGuard.Api.Models;

namespace LeakGuard.Api.Contracts;

public record ImmersionTestRequest(
    Guid ContainerId,
    Guid DeviceId,
    Guid SealTypeId,
    Guid OperatorId,

    [Range(1, 86400)]
    int PlannedDurationSeconds,

    [Range(0, 100)]
    double HumidityThreshold,

    [StringLength(2000)]
    string? Notes,

    Guid? PreviousTestId = null
);

public record ImmersionTestResponse(
    Guid Id,
    Guid ContainerId,
    Guid DeviceId,
    Guid SealTypeId,
    Guid OperatorId,
    Guid? PreviousTestId,
    TestStatus Status,
    int PlannedDurationSeconds,
    double HumidityThreshold,
    DateTime CreatedAt,
    DateTime? StartedAt,
    DateTime? FinishedAt,
    string? Notes
);
