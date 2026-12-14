using System.ComponentModel.DataAnnotations;

namespace LeakGuard.Api.Contracts;

public record UpdateSettingsRequest(
    [Range(0, 100)]
    double DefaultHumidityThreshold,

    [Range(1, 86400)]
    int DefaultTestDurationSeconds
);
