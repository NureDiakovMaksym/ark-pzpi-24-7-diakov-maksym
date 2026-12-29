using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RefactoringMethods.Data;

namespace RefactoringMethods.Before;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AppDbContext dbContext) : ControllerBase
{
    private readonly AppDbContext _dbContext = dbContext;

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(
        CancellationToken cancellationToken)
    {
        Response.Headers["Cache-Control"] = "no-store";
        var userIdClaim = User.FindFirst("sub")?.Value;
        var sessionIdClaim = User.FindFirst("sid")?.Value;

        if (!Guid.TryParse(userIdClaim, out var userId) ||
            !Guid.TryParse(sessionIdClaim, out var sessionId))
        {
            return Unauthorized();
        }

        var now = DateTime.UtcNow;
        await _dbContext.UserSessions
            .Where(session =>
                session.Id == sessionId &&
                session.UserId == userId &&
                session.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    session => session.RevokedAtUtc, (DateTime?)now),
                cancellationToken);
        return NoContent();
    }
}
