using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace RefactoringMethods.After;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(
        [FromServices] SessionRevocationService sessionService,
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
        await sessionService.RevokeAsync(userId, sessionId, now, cancellationToken);
        return NoContent();
    }
}
