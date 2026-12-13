using Microsoft.AspNetCore.Mvc;
namespace Carcinus.Web.Controllers;
[ApiController]
public sealed class WellKnownController : ControllerBase
{
    [HttpGet("/.well-known/meetings.json")]
    public IActionResult MeetingsDiscovery() => Ok(Carcinus.Infrastructure.Collaboration.CollaborationCatalog.Describe());
}
