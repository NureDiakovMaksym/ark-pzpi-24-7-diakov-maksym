using System.ComponentModel.DataAnnotations;

namespace LeakGuard.Api.Contracts;

public record RegisterRequest(
    [Required, StringLength(100)] string Name,
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password
);

public record LoginRequest(
    [Required, EmailAddress, StringLength(254)] string Email,
    [Required, StringLength(128)] string Password
);

public record AuthResponse(
    Guid UserId,
    string Name,
    string Email,
    string Role,
    string AccessToken,
    DateTime ExpiresAt
);
