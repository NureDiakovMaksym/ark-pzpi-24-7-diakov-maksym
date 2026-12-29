using Microsoft.AspNetCore.Mvc;

namespace RefactoringMethods.After;

// Навчальний приклад GET /api/health на основі Stellora.
[ApiController]
[Route("api/health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new
        {
            status = "ok",
            service = "stellora-backend"
        });
    }
}
