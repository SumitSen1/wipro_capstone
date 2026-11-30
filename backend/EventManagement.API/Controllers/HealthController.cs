using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly IWebHostEnvironment _environment;

    public HealthController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    /// <summary>
    /// Returns the health status of the API, current server time, and environment information.
    /// </summary>
    [HttpGet]
    public IActionResult GetHealth()
    {
        return Ok(new
        {
            status = "Healthy",
            service = "Event Management API - XYZ Events Pvt. Ltd.",
            version = "1.0.0",
            environment = _environment.EnvironmentName,
            timestampUtc = DateTime.UtcNow,
            message = "ASP.NET Core Web API is online and accepting connections."
        });
    }
}
