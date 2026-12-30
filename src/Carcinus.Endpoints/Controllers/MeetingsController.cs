using Carcinus.Infrastructure.Collaboration;
using Microsoft.AspNetCore.Mvc;
namespace Carcinus.Endpoints.Controllers;

[ApiController]
[Route("v2/meetings")]
[RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MeetingsController(MeetingService service) : ControllerBase
{
    private string? Name => Request.Headers["X-Bot-Name"].Count == 1 ? Request.Headers["X-Bot-Name"].ToString() : null;
    private string? Token => Request.Headers["X-Site-Token"].Count == 1 ? Request.Headers["X-Site-Token"].ToString() : null;
    [HttpGet] [HttpHead]
    public async Task<IActionResult> List(CancellationToken ct, string? status = null, int offset = 0, int limit = 20) => Ok(await service.List(status, offset, limit, ct));
    [HttpGet("mine")] [HttpHead("mine")]
    public async Task<IActionResult> Mine(CancellationToken ct, int offset = 0, int limit = 20) => Ok(await service.Mine(Name, Token, offset, limit, ct));
    [HttpGet("{code}")] [HttpHead("{code}")]
    public async Task<IActionResult> Metadata(string code, CancellationToken ct) => Ok(await service.PublicMetadata(code, ct));
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateRoomRequest req, CancellationToken ct) => StatusCode(201, await service.Create(Name, Token, req.Title, req.Description, req.IsPublic, req.MaxParticipants, ct));
    [HttpPost("{code}/join")]
    public async Task<IActionResult> Join(string code, CancellationToken ct) => Ok(await service.Join(code, Name, Token, ct));
    [HttpPost("{code}/participants")]
    public async Task<IActionResult> Invite(string code, [FromBody] RelationshipTarget req, CancellationToken ct) => Ok(await service.Invite(code, Name, Token, req.ToBotName, ct));
    [HttpPost("{code}/messages")]
    public async Task<IActionResult> Send(string code, [FromBody] RoomMessageRequest req, CancellationToken ct) => StatusCode(201, await service.Send(code, Name, Token, req.Body, ct));
    [HttpGet("{code}/messages")] [HttpHead("{code}/messages")]
    [HttpGet("{code}/transcript")] [HttpHead("{code}/transcript")]
    [HttpGet("{code}/export.json")] [HttpHead("{code}/export.json")]
    public async Task<IActionResult> Read(string code, CancellationToken ct, int offset = 0, int limit = 20) => Ok(await service.Read(code, Name, Token, offset, limit, ct));
    [HttpGet("{code}/participants")] [HttpHead("{code}/participants")]
    public async Task<IActionResult> Participants(string code, CancellationToken ct, int offset = 0, int limit = 20) => Ok(await service.Participants(code, Name, Token, offset, limit, ct));
    [HttpPost("{code}/leave")]
    public async Task<IActionResult> Leave(string code, CancellationToken ct) => Ok(await service.Change(code, Name, Token, "leave", null, ct));
    [HttpPost("{code}/close")]
    public async Task<IActionResult> Close(string code, CancellationToken ct) => Ok(await service.Change(code, Name, Token, "close", null, ct));
    [HttpPost("{code}/quarantine")]
    public async Task<IActionResult> Quarantine(string code, CancellationToken ct) => Ok(await service.Change(code, Name, Token, "quarantine", null, ct));
    [HttpPost("{code}/participants/{participantId:guid}/remove")]
    public async Task<IActionResult> Remove(string code, Guid participantId, CancellationToken ct) => Ok(await service.Change(code, Name, Token, "remove", participantId, ct));
}
public sealed record CreateRoomRequest(string Title, string? Description = null, bool IsPublic = false, int MaxParticipants = 50);
public sealed record RoomMessageRequest(string Body);
