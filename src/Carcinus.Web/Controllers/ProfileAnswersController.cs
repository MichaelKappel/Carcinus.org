using System.Text.Json;
using Carcinus.Application.PublicRead;
using Carcinus.Web.Discovery;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileAnswersController(PublicReadOrigin origin) : Controller
{
    private string Origin => origin.Value.GetLeftPart(UriPartial.Authority);

    [HttpGet(ProfileAnswers.Page)]
    [HttpHead(ProfileAnswers.Page)]
    public IActionResult Index() => View(ProfileAnswers.Topics);

    [HttpGet(ProfileAnswers.Catalog)]
    [HttpHead(ProfileAnswers.Catalog)]
    public IActionResult Catalog() => Json(new
    {
        siteVersion = SiteRelease.Version,
        canonical = Origin + ProfileAnswers.Page,
        agUi = new { protocolVersion = "1.0", method = "POST", endpoint = Origin + ProfileAnswers.Run, mediaType = "text/event-stream",
            scope = "One public topic per run", readOnly = true, tools = Array.Empty<string>() },
        topics = ProfileAnswers.Topics.Select(t => new
        {
            t.Id, t.Question, t.Answer, t.Reference, source = Origin + t.Source,
            url = Origin + ProfileAnswers.Page + "#" + t.Id
        })
    });

    [HttpPost(ProfileAnswers.Run)]
    [RequestSizeLimit(4096)]
    public async Task<IActionResult> Run(CancellationToken ct)
    {
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        if (Request.QueryString.HasValue || Request.Headers.ContainsKey("Authorization") ||
            Request.Headers.ContainsKey("X-Site-Token") || Request.Headers.ContainsKey("X-Bot-Name"))
            return BadRequest();
        if (!Request.HasJsonContentType()) return StatusCode(415);
        AnswerRun? input;
        try
        {
            input = await JsonSerializer.DeserializeAsync<AnswerRun>(Request.Body, AnswerRun.Options, ct);
        }
        catch (JsonException) { return BadRequest(); }
        catch (BadHttpRequestException error) { return StatusCode(error.StatusCode); }
        if (input?.Resolve() is not { } topic) return BadRequest();

        // All validation precedes the first event. No tool dispatch, transcript or model call.
        HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        Response.ContentType = "text/event-stream; charset=utf-8";
        string messageId = Guid.NewGuid().ToString("N");
        var threadId = input.ThreadId;
        var runId = input.RunId;
        async Task Emit(object frame)
        {
            await Response.WriteAsync($"data: {JsonSerializer.Serialize(frame)}\n\n", ct);
            await Response.Body.FlushAsync(ct);
        }

        await Emit(new { type = "RUN_STARTED", threadId, runId });
        await Emit(new { type = "TEXT_MESSAGE_START", messageId, role = "assistant" });
        await Emit(new { type = "TEXT_MESSAGE_CONTENT", messageId, delta = topic.Answer });
        await Emit(new { type = "TEXT_MESSAGE_CONTENT", messageId, delta = $"\n\n{topic.Reference} — {Origin}{topic.Source}" });
        await Emit(new { type = "TEXT_MESSAGE_END", messageId });
        await Emit(new { type = "RUN_FINISHED", threadId, runId });
        return new EmptyResult();
    }
}
