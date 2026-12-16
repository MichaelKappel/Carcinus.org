using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

public sealed class SeoController : Controller
{
    [HttpGet("/robots.txt")]
    [ResponseCache(Duration = 3600)]
    public IActionResult RobotsTxt([FromServices] Carcinus.Application.PublicRead.PublicReadOrigin origin)
    {
        string baseUrl = origin.Value.GetLeftPart(UriPartial.Authority);
        string content = new Carcinus.Infrastructure.Services.SeoMetadataService().GenerateRobotsTxt(baseUrl);
        return Content(content, "text/plain; charset=utf-8");
    }
}
