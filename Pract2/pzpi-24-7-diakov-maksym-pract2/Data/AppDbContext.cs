using Microsoft.EntityFrameworkCore;

namespace RefactoringMethods.Data;

// Мінімальна модель Stellora для ізольованої демонстрації.
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : DbContext(options)
{
    public DbSet<UserSession> UserSessions => Set<UserSession>();
}

public sealed class UserSession
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
