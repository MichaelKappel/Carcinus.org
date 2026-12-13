using Carcinus.Application.Queries.Content;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AgentContentController : Controller
{
    private readonly IMediator _mediator;

    public AgentContentController(IMediator mediator) => _mediator = mediator;

    [HttpGet("/llms.txt")]
    public async Task<IActionResult> LlmsTxt(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetLlmstxtQuery(), ct);
        return Content(result.Content, result.ContentType);
    }

    [HttpGet("/llms-full.txt")]
    public async Task<IActionResult> LlmsFullTxt(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetLlmstxtFullQuery(), ct);
        return Content(result.Content, result.ContentType);
    }

    [HttpGet("/instructions.md")]
    public async Task<IActionResult> Instructions(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetInstructionsQuery(), ct);
        return Content(result.Content, result.ContentType);
    }

    [HttpGet("/sites.md")]
    public async Task<IActionResult> Sites(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetSitesMarkdownQuery(), ct);
        return Content(result.Content, result.ContentType);
    }
}
