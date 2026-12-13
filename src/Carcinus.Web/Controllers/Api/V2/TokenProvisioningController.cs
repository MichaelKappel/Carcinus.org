using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers.Api.V2;

[ApiController]
[Route("v2")]
public sealed class TokenProvisioningController : ControllerBase
{
    private static readonly List<object> _webhooks = new();
    [HttpGet("meetings/webhooks")] public IActionResult ListWebhooks() => Ok(new { count = _webhooks.Count, webhooks = _webhooks });
    [HttpPost("meetings/webhooks")] public IActionResult SubscribeWebhook([FromBody] WebhookSubscribeRequest req) { if (string.IsNullOrWhiteSpace(req.CallbackUrl)) return BadRequest(); var wh = new { id = Guid.NewGuid(), url = req.CallbackUrl, events = req.Events ?? new[] { "MeetingMessagePosted" } }; _webhooks.Add(wh); return Ok(wh); }
    [HttpDelete("meetings/webhooks/{id:guid}")] public IActionResult UnsubscribeWebhook(Guid id) { _webhooks.RemoveAll(w => ((dynamic)w).id == id); return Ok(new { status = "removed" }); }


}

public sealed class WebhookSubscribeRequest { public string CallbackUrl { get; init; } = ""; public string[]? Events { get; init; } }
