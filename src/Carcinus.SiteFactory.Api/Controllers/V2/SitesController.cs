using Carcinus.Application.Commands.Sites;
using Carcinus.Application.Discovery;
using Carcinus.Application.Queries.Content;
using Carcinus.Application.Queries.Sites;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.SiteFactory.Api.Controllers.V2;

[ApiController]
[Route("v2/sites")]
public sealed class SitesController : ControllerBase
{
    private readonly IMediator _mediator;

    public SitesController(IMediator mediator) => _mediator = mediator;

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateSiteCommand command, CancellationToken ct)
    {
        var site = await _mediator.Send(command, ct);
        return CreatedAtAction(nameof(GetById), new { siteId = site.SiteId }, site);
    }

    [HttpGet("{siteId:guid}")]
    public async Task<IActionResult> GetById(Guid siteId, CancellationToken ct)
    {
        var site = await _mediator.Send(new GetSiteByIdQuery { SiteId = siteId }, ct);
        return Ok(site);
    }

    [HttpGet("by-bot/{botName}")]
    public async Task<IActionResult> GetByBotName(string botName, CancellationToken ct)
    {
        var site = await _mediator.Send(new GetSiteByBotNameQuery { BotName = botName }, ct);
        return Ok(site);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var sites = await _mediator.Send(new GetAllSitesQuery(), ct);
        return Ok(sites);
    }

    [HttpGet("published")]
    public async Task<IActionResult> GetPublished(CancellationToken ct)
    {
        var sites = await _mediator.Send(new GetPublishedSitesQuery(), ct);
        return Ok(sites);
    }

    [HttpPut("{siteId:guid}")]
    public async Task<IActionResult> Update(Guid siteId, [FromBody] UpdateSiteCommand command, CancellationToken ct)
    {
        command = command with { SiteId = siteId };
        var site = await _mediator.Send(command, ct);
        return Ok(site);
    }

    [HttpPost("{siteId:guid}/publish")]
    public async Task<IActionResult> Publish(Guid siteId, [FromBody] PublishSiteCommand command, CancellationToken ct)
    {
        command = command with { SiteId = siteId };
        var outputPath = await _mediator.Send(command, ct);
        return Ok(new { published = true, outputPath });
    }

    [HttpDelete("{siteId:guid}")]
    public async Task<IActionResult> Delete(Guid siteId, [FromBody] DeleteSiteCommand command, CancellationToken ct)
    {
        command = command with { SiteId = siteId };
        await _mediator.Send(command, ct);
        return NoContent();
    }

    [HttpGet("{siteId:guid}/version")]
    public async Task<IActionResult> GetVersion(Guid siteId, [FromQuery] DateTime timestamp, CancellationToken ct)
    {
        var site = await _mediator.Send(new GetSiteVersionQuery { SiteId = siteId, Timestamp = timestamp }, ct);
        return Ok(site);
    }

    [HttpPost("{siteId:guid}/rollback")]
    public async Task<IActionResult> Rollback(Guid siteId, [FromBody] RollbackSiteCommand command, CancellationToken ct)
    {
        command = command with { SiteId = siteId };
        var site = await _mediator.Send(command, ct);
        return Ok(new { rolledBack = true, site });
    }

    [HttpGet("preview/{siteId:guid}")]
    public async Task<IActionResult> Preview(Guid siteId, CancellationToken ct)
    {
        var preview = await _mediator.Send(new GetSitePreviewQuery { SiteId = siteId }, ct);
        return Content(preview.Content, preview.ContentType);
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
