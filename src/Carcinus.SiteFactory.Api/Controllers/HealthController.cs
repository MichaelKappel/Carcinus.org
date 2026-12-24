using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Carcinus.Infrastructure.Persistence;

namespace Carcinus.SiteFactory.Api.Controllers;

[ApiController]
public class HealthController : ControllerBase
{
    private readonly SiteFactoryDbContext _siteDb;
    private readonly GrowthDbContext _growthDb;
    private readonly ILogger<HealthController> _logger;

    public HealthController(SiteFactoryDbContext siteDb, GrowthDbContext growthDb, ILogger<HealthController> logger)
    {
        _logger = logger;
        _siteDb = siteDb;
        _growthDb = growthDb;
    }

    [HttpGet("health")]
    public async Task<IActionResult> GetHealth()
    {
        var checks = new Dictionary<string, object>();
        var healthy = true;

        try
        {
            await _siteDb.Database.ExecuteSqlRawAsync("SELECT 1");
            checks["siteDatabase"] = "connected";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Health check failed: {Check}", "siteDatabase");
            checks["siteDatabase"] = "unavailable";
            healthy = false;
        }

        try
        {
            await _growthDb.Database.ExecuteSqlRawAsync("SELECT 1");
            checks["growthDatabase"] = "connected";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Health check failed: {Check}", "growthDatabase");
            checks["growthDatabase"] = "unavailable";
            healthy = false;
        }

        // Monitors read the status code, not the body.
        return StatusCode(healthy ? 200 : 503, new
        {
            status = healthy ? "Healthy" : "Degraded",
            timestampUtc = DateTime.UtcNow.ToString("O"),
            checks
        });
    }
}
