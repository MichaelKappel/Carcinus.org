using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
namespace Carcinus.Web.Controllers;
[ApiController]
public sealed partial class WellKnownController(IConfiguration configuration) : ControllerBase
{
    [HttpGet("/.well-known/meetings.json")]
    public IActionResult MeetingsDiscovery() => Ok(Carcinus.Infrastructure.Collaboration.CollaborationCatalog.Describe());

    /// <summary>OpenAI reads this address to see that its plugin portal and this site belong together. The value comes from the portal and is no secret.</summary>
    [HttpGet("/.well-known/openai-apps-challenge")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult OpenAiChallenge() => configuration["OpenAi:AppsChallenge"]?.Trim() is { } token && Token().IsMatch(token) ? Content(token, "text/plain; charset=utf-8") : NotFound();

    [GeneratedRegex(@"^[\x21-\x7E]{8,512}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Token();
}
