using System.ComponentModel.DataAnnotations;
using LeakGuard.Api.Models;

namespace LeakGuard.Api.Contracts;

public record CreateContainerRequest(
    [Required, StringLength(100)]
    string SerialNumber,

    [Required, StringLength(200)]
    string Name,

    [StringLength(1000)]
    string? Description
);

public record UpdateContainerRequest(
    [Required, StringLength(100)]
    string SerialNumber,

    [Required, StringLength(200)]
    string Name,

    [StringLength(1000)]
    string? Description
);

public record ContainerResponse(
    Guid Id,
    string SerialNumber,
    string Name,
    string? Description,
    ContainerStatus Status,
    DateTime CreatedAt
);