using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Carcinus.Infrastructure.Persistence;

namespace Carcinus.SiteFactory.Api.Controllers;

[ApiController]
public class HealthController : ControllerBase
{
    private readonly SiteFactoryDbContext _siteDb;
    private readonly GrowthDbContext _growthDb;

    public HealthController(SiteFactoryDbContext siteDb, GrowthDbContext growthDb)
    {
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
            checks["siteDatabase"] = new { status = "error", message = ex.Message };
            healthy = false;
        }

        try
        {
            await _growthDb.Database.ExecuteSqlRawAsync("SELECT 1");
            checks["growthDatabase"] = "connected";
        }
        catch (Exception ex)
        {
            checks["growthDatabase"] = new { status = "error", message = ex.Message };
            healthy = false;
        }

        return Ok(new
        {
            status = healthy ? "Healthy" : "Degraded",
            timestampUtc = DateTime.UtcNow.ToString("O"),
            runtime = $"{Environment.OSVersion} / .NET {Environment.Version}",
            checks
        });
    }
}
