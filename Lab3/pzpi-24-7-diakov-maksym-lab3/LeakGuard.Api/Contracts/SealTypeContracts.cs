using System.ComponentModel.DataAnnotations;

namespace LeakGuard.Api.Contracts;

public record SealTypeRequest(
    [Required, StringLength(100)] string Name,
    [Required, StringLength(100)] string Material,
    [StringLength(1000)] string? Description
);

public record SealTypeResponse(
    Guid Id,
    string Name,
    string Material,
    string? Description
);
