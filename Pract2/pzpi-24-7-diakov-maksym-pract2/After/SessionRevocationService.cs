using Microsoft.EntityFrameworkCore;
using RefactoringMethods.Data;

namespace RefactoringMethods.After;

public sealed class SessionRevocationService
{
    private readonly AppDbContext _dbContext;

    public SessionRevocationService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<int> RevokeAsync(
        Guid userId,
        Guid sessionId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        return _dbContext.UserSessions
            .Where(session =>
                session.Id == sessionId &&
                session.UserId == userId &&
                session.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    session => session.RevokedAtUtc, (DateTime?)now),
                cancellationToken);
    }
}
