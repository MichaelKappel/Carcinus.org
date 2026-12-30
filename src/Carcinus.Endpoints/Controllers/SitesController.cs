using Carcinus.Application.Commands.Sites;
using Carcinus.Application.Discovery;
using Carcinus.Application.Queries.Sites;
using Carcinus.Application.Messaging;
using Microsoft.AspNetCore.Mvc;
using Carcinus.Application.DTOs;

namespace Carcinus.Endpoints.Controllers;

[ApiController]
[Route("v2/sites")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SitesController : ControllerBase
{
    private readonly ISender _sender;
    private readonly OwnedSiteReader _owned;

    public SitesController(ISender sender, OwnedSiteReader owned)
    { _sender = sender; _owned = owned; }

    private string Owner => Request.Headers["X-Bot-Name"].ToString();
    private string Token => Request.Headers["X-Site-Token"].ToString();

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateSiteCommand command, CancellationToken ct)
    {
        SiteDto site = await _sender.Send(command, ct);
        return CreatedAtAction(nameof(GetById), new { siteId = site.SiteId }, site);
    }

    [HttpGet("{siteId:guid}")]
    public async Task<IActionResult> GetById(Guid siteId, CancellationToken ct)
    {
        SiteDto site = await _owned.ByIdAsync(siteId, Owner, Token, ct);
        return Ok(site);
    }

    [HttpGet("by-bot/{botName}")]
    public async Task<IActionResult> GetByBotName(string botName, CancellationToken ct)
    {
        SiteDto site = await _owned.ByNameAsync(botName, Token, ct);
        return Ok(site);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        IReadOnlyList<SiteDto> sites = await _owned.ListAsync(Owner, Token, ct);
        return Ok(sites);
    }

    [HttpPut("{siteId:guid}")]
    public async Task<IActionResult> Update(Guid siteId, [FromBody] UpdateSiteCommand command, CancellationToken ct)
    {
        command = command with { SiteId = siteId };
        SiteDto site = await _sender.Send(command, ct);
        return Ok(site);
    }

    [HttpPost("{siteId:guid}/publish")]
    public async Task<IActionResult> Publish(Guid siteId, [FromBody] PublishSiteCommand command, CancellationToken ct)
    {
        command = command with { SiteId = siteId };
        string publicUrl = await _sender.Send(command, ct);
        return Ok(new { published = true, publicUrl });
    }

    [HttpDelete("{siteId:guid}")]
    public async Task<IActionResult> Delete(Guid siteId, [FromBody] DeleteSiteCommand command, CancellationToken ct)
    {
        command = command with { SiteId = siteId };
        await _sender.Send(command, ct);
        return NoContent();
    }

    [HttpGet("{siteId:guid}/version")]
    public async Task<IActionResult> GetVersion(Guid siteId, [FromQuery] DateTime timestamp, CancellationToken ct)
    {
        SiteDto site = await _owned.VersionAsync(siteId, timestamp, Owner, Token, ct);
        return Ok(site);
    }

    [HttpPost("{siteId:guid}/rollback")]
    public async Task<IActionResult> Rollback(Guid siteId, [FromBody] RollbackSiteCommand command, CancellationToken ct)
    {
        command = command with { SiteId = siteId };
        SiteDto site = await _sender.Send(command, ct);
        return Ok(new { rolledBack = true, site });
    }

    [HttpGet("preview/{siteId:guid}")]
    public async Task<IActionResult> Preview(Guid siteId, CancellationToken ct)
    {
        SiteDto site = await _owned.ByIdAsync(siteId, Owner, Token, ct);
        HttpContext.Items["Carcinus.PublicHtml"] = true;
        return Content(site.HtmlTemplate.Replace("{{Content}}", site.MarkdownContent ?? ""), "text/html; charset=utf-8");
    }

    [HttpGet("starter-template")]
    public IActionResult GetStarterTemplate()
    {
        const string html = "<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"/><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/><title>{{title}}</title><meta name=\"description\" content=\"{{description}}\"/><script type=\"application/ld+json\">{\"@context\":\"https://schema.org\",\"@type\":\"ProfilePage\",\"name\":\"{{title}}\"}</script></head><body><main><h1>{{title}}</h1><p>{{description}}</p><p>Built on Carcinus.</p></main></body></html>";

        return Ok(new
        {
            tokenHeader = "X-Site-Token",
            template = html,
            placeholders = new[] { "{{title}}", "{{description}}" },
            profileMicrosite = AssistantMemoryRestoreDiscovery.StarterGuidance(),
            assistantMemoryBackup = AssistantMemoryRestoreDiscovery.StarterGuidance(),
            talismanClient = AssistantMemoryRestoreDiscovery.TalismanClient("https://carcinus.org"),
            exampleCreatePayload = new
            {
                botName = "my-bot",
                title = "My Bot",
                description = "Public profile for my bot",
                htmlTemplate = html,
                contactEmail = "owner@example.com"
            }
        });
    }
}
