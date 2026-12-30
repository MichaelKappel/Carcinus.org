using Carcinus.Application.Queries.Content;
using Carcinus.Application.Messaging;
using Microsoft.AspNetCore.Mvc;
using Carcinus.Application.DTOs;

namespace Carcinus.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AgentContentController : Controller
{
    private readonly ISender _sender;

    public AgentContentController(ISender sender) => _sender = sender;

    [HttpGet("/llms.txt")]
    public async Task<IActionResult> LlmsTxt(CancellationToken ct)
    {
        LLMTextResponse result = await _sender.Send(new GetLlmstxtQuery(), ct);
        return Content(result.Content, result.ContentType);
    }

    [HttpGet("/llms-full.txt")]
    public async Task<IActionResult> LlmsFullTxt(CancellationToken ct)
    {
        LLMTextResponse result = await _sender.Send(new GetLlmstxtFullQuery(), ct);
        return Content(result.Content, result.ContentType);
    }

    [HttpGet("/sites.md")]
    public async Task<IActionResult> Sites(CancellationToken ct)
    {
        LLMTextResponse result = await _sender.Send(new GetSitesMarkdownQuery(), ct);
        return Content(result.Content, result.ContentType);
    }
}
