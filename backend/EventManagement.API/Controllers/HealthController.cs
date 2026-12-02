using EventManagement.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public HealthController(ApplicationDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Returns the health status of the API, current server time, and environment information.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetHealth()
    {
        var databaseAvailable = await _context.Database.CanConnectAsync();
        var health = new
        {
            status = databaseAvailable ? "Healthy" : "Unhealthy",
            database = databaseAvailable ? "Healthy" : "Unavailable",
            service = "Event Management API",
            version = "1.0.0",
            timestampUtc = DateTime.UtcNow
        };

        return databaseAvailable ? Ok(health) : StatusCode(StatusCodes.Status503ServiceUnavailable, health);
    }
}
