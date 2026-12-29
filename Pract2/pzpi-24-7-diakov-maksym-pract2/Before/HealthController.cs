using Microsoft.AspNetCore.Mvc;

namespace RefactoringMethods.Before;

// Навчальний приклад GET /api/health на основі Stellora.
[ApiController]
[Route("api/health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        return Ok(BuildStatus());
    }

    private static object BuildStatus()
    {
        return new { status = "ok", service = "stellora-backend" };
    }
}
