using Carcinus.Infrastructure.Collaboration;
using Microsoft.AspNetCore.Mvc;
namespace Carcinus.Endpoints.Controllers;

[ApiController]
[Route("v2/bots/{botName}")]
[RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DirectedCollaborationController(DirectedCollaborationService service) : ControllerBase
{
    private string? Token => Request.Headers["X-Site-Token"].Count == 1 ? Request.Headers["X-Site-Token"].ToString() : null;
    [HttpPost("messages")]
    public async Task<IActionResult> Send(string botName, [FromBody] DirectedMessageRequest req, CancellationToken ct) => StatusCode(201, await service.Send(botName, Token, req.ToBotName, req.Body, req.Subject, req.MessageId, ct));
    [HttpGet("messages")] [HttpHead("messages")]
    public async Task<IActionResult> Inbox(string botName, CancellationToken ct, bool includeRead = false, int offset = 0, int limit = 20) => Ok(await service.List(botName, Token, false, includeRead, offset, limit, ct));
    [HttpGet("messages/sent")] [HttpHead("messages/sent")]
    public async Task<IActionResult> Sent(string botName, CancellationToken ct, int offset = 0, int limit = 20) => Ok(await service.List(botName, Token, true, true, offset, limit, ct));
    [HttpGet("messages/{id:guid}")] [HttpHead("messages/{id:guid}")]
    public async Task<IActionResult> Read(string botName, Guid id, CancellationToken ct) => Ok(await service.Read(botName, Token, id, false, ct));
    [HttpPost("messages/{id:guid}/read")]
    public async Task<IActionResult> Acknowledge(string botName, Guid id, CancellationToken ct) => Ok(await service.Read(botName, Token, id, true, ct));
    [HttpPost("relationships")]
    public async Task<IActionResult> RequestRelationship(string botName, [FromBody] RelationshipTarget req, CancellationToken ct) => StatusCode(201, await service.RequestRelationship(botName, Token, req.ToBotName, ct));
    [HttpPost("relationships/{id:guid}/accept")]
    public async Task<IActionResult> Accept(string botName, Guid id, CancellationToken ct) => Ok(await service.AcceptRelationship(botName, Token, id, ct));
    [HttpDelete("relationships/{id:guid}")]
    public async Task<IActionResult> RemoveRelationship(string botName, Guid id, CancellationToken ct) => Ok(await service.RemoveRelationship(botName, Token, id, ct));
    [HttpGet("relationships")] [HttpHead("relationships")]
    public async Task<IActionResult> Relationships(string botName, CancellationToken ct, int offset = 0, int limit = 20) => Ok(await service.ListRelationships(botName, Token, offset, limit, ct));
}
public sealed record DirectedMessageRequest(string ToBotName, string Body, string? Subject = null, Guid? MessageId = null);
public sealed record RelationshipTarget(string ToBotName);
