using Microsoft.AspNetCore.Mvc;

namespace GroceryStore.Api.Features.Health;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok" });
}
