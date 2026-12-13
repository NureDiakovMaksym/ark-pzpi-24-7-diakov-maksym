using LeakGuard.Api.Models;

namespace LeakGuard.Api.Contracts;

public record UpdateUserAccessRequest(
    UserRole Role,
    bool IsActive
);
