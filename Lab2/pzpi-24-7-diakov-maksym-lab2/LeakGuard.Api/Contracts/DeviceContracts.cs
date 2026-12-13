using System.ComponentModel.DataAnnotations;

namespace LeakGuard.Api.Contracts;

public record DeviceRequest(
    [Required, StringLength(100)] string SerialNumber,
    [Required, StringLength(200)] string Name,
    bool IsActive = true
);

public record DeviceResponse(
    Guid Id,
    string SerialNumber,
    string Name,
    bool IsActive,
    DateTime? LastSeenAt,
    DateTime CreatedAt
);
