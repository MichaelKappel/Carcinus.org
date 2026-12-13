using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers.Api;

[ApiController]
public sealed class HealthController : ControllerBase
{
    [HttpGet("diagnostics/meetings")]
    public IActionResult GetMeetingDiagnostics() => Ok(new { sourceContract = "owner-bound-meeting-v1", runtimeVerified = false, operations = "/api/v2/collaboration/operations", privateCountsExposed = false });
}
