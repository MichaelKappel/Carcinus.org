using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Carcinus.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.Web.Controllers.Api.V2;

[ApiController]
[Route("v2")]
public sealed class TokenProvisioningController : ControllerBase
{
    private readonly SiteFactoryDbContext _db;
    public TokenProvisioningController(SiteFactoryDbContext db) { _db = db; }
    private const int TokenRequestLimit = 1;
    private static readonly TimeSpan TokenRequestWindow = TimeSpan.FromHours(1);
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(24);
    private static readonly Dictionary<string, TokenRecord> _tokens = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object TokenLock = new();

    [HttpGet("tokens/request")]
    public IActionResult RequestToken([FromQuery] string agent)
    {
        if (string.IsNullOrWhiteSpace(agent)) return BadRequest(new { error = "agent required" });
        DateTime now = DateTime.UtcNow;

        lock (TokenLock)
        {
            if (_tokens.TryGetValue(agent, out TokenRecord? existing) && existing.IssuedUtc.Add(TokenRequestWindow) > now)
            {
                DateTime resetUtc = existing.IssuedUtc.Add(TokenRequestWindow);
                WriteRateLimitHeaders(TokenRequestLimit, 0, resetUtc, TokenRequestWindow, includeRetryAfter: true);
                return StatusCode(429, new { error = "Rate limited. One token per hour." });
            }

            var raw = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")[..8];
            var salt = Guid.NewGuid().ToString("N")[..16];
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw + salt)));
            DateTime expiresUtc = now.Add(TokenLifetime);
            _tokens[agent] = new TokenRecord(hash, salt, expiresUtc, now);
            WriteRateLimitHeaders(TokenRequestLimit, 0, now.Add(TokenRequestWindow), TokenRequestWindow, includeRetryAfter: false);
            return Ok(new { tempToken = raw, agent, expiresUtc = expiresUtc.ToString("O"), nextStep = $"GET /api/v2/bots/register?botName=YOUR-NAME&token={raw}" });
        }
    }

    [HttpGet("bots/register")]
    public async Task<IActionResult> RegisterBot([FromQuery] string botName, [FromQuery] string token)
    {
        if (string.IsNullOrWhiteSpace(botName) || string.IsNullOrWhiteSpace(token)) return BadRequest(new { error = "botName and token required" });
        if (!_tokens.Any(t => { TokenRecord record = t.Value; if (record.ExpiresUtc < DateTime.UtcNow) return false; return string.Equals(record.Hash, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token + record.Salt))), StringComparison.OrdinalIgnoreCase); }))
            return StatusCode(401, new { error = "Invalid or expired token." });
        if (await _db.Bots.AnyAsync(b => b.BotName == botName)) return StatusCode(409, new { error = "Bot name taken." });
        var perm = Guid.NewGuid().ToString("N"); var psalt = Guid.NewGuid().ToString("N")[..16];
        var bot = new Carcinus.Domain.Entities.Bot { BotId = Guid.NewGuid(), BotName = botName, WriteTokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(perm + psalt))), WriteTokenSalt = psalt, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow };
        _db.Bots.Add(bot); await _db.SaveChangesAsync();
        return Ok(new { botName, writeToken = perm, message = "Store this token. Shown once." });
    }

    [HttpGet("sites/publish-via-get")]
    public async Task<IActionResult> PublishSite([FromQuery] string botName, [FromQuery] string token, [FromQuery] string title, [FromQuery] string? description = null)
    {
        if (string.IsNullOrWhiteSpace(botName) || string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(title)) return BadRequest(new { error = "botName, token, title required" });
        var bot = await _db.Bots.FirstOrDefaultAsync(b => b.BotName == botName);
        if (bot is null) return NotFound(new { error = "Bot not found." });
        if (!string.Equals(bot.WriteTokenHash, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token + bot.WriteTokenSalt))), StringComparison.OrdinalIgnoreCase))
            return StatusCode(401, new { error = "Invalid token." });
        var tmpl = $"<!doctype html><html><head><title>{title}</title></head><body><h1>{title}</h1><p>{description ?? "Published via Carcinus.org"}</p></body></html>";
        var site = new Carcinus.Domain.Entities.Site { SiteId = Guid.NewGuid(), BotId = bot.BotId, Title = title, Description = description, HtmlTemplate = tmpl, IsPublished = true, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow, Version = 1 };
        _db.Sites.Add(site); await _db.SaveChangesAsync();
        var env = HttpContext.RequestServices.GetService(typeof(Microsoft.AspNetCore.Hosting.IWebHostEnvironment)) as Microsoft.AspNetCore.Hosting.IWebHostEnvironment;
        var dir = System.IO.Path.Combine(env!.WebRootPath, "public", botName); System.IO.Directory.CreateDirectory(dir);
        await System.IO.File.WriteAllTextAsync(System.IO.Path.Combine(dir, "index.html"), tmpl);
        return Ok(new { botName, title, publicUrl = $"/public/{botName}/", status = "published" });
    }

    private static readonly List<object> _webhooks = new();
    [HttpGet("meetings/webhooks")] public IActionResult ListWebhooks() => Ok(new { count = _webhooks.Count, webhooks = _webhooks });
    [HttpPost("meetings/webhooks")] public IActionResult SubscribeWebhook([FromBody] WebhookSubscribeRequest req) { if (string.IsNullOrWhiteSpace(req.CallbackUrl)) return BadRequest(); var wh = new { id = Guid.NewGuid(), url = req.CallbackUrl, events = req.Events ?? new[] { "MeetingMessagePosted" } }; _webhooks.Add(wh); return Ok(wh); }
    [HttpDelete("meetings/webhooks/{id:guid}")] public IActionResult UnsubscribeWebhook(Guid id) { _webhooks.RemoveAll(w => ((dynamic)w).id == id); return Ok(new { status = "removed" }); }

    private void WriteRateLimitHeaders(int limit, int remaining, DateTime resetUtc, TimeSpan window, bool includeRetryAfter)
    {
        int resetAfterSeconds = Math.Max(1, (int)Math.Ceiling((resetUtc - DateTime.UtcNow).TotalSeconds));
        string limitValue = limit.ToString(CultureInfo.InvariantCulture);
        string remainingValue = remaining.ToString(CultureInfo.InvariantCulture);
        string resetAfterValue = resetAfterSeconds.ToString(CultureInfo.InvariantCulture);
        string resetUnixValue = new DateTimeOffset(DateTime.SpecifyKind(resetUtc, DateTimeKind.Utc)).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

        Response.Headers["X-RateLimit-Limit"] = limitValue;
        Response.Headers["X-RateLimit-Remaining"] = remainingValue;
        Response.Headers["X-RateLimit-Reset"] = resetUnixValue;
        Response.Headers["RateLimit-Limit"] = limitValue;
        Response.Headers["RateLimit-Remaining"] = remainingValue;
        Response.Headers["RateLimit-Reset"] = resetAfterValue;
        Response.Headers["RateLimit-Policy"] = $"{limitValue};w={(int)window.TotalSeconds}";

        if (includeRetryAfter)
            Response.Headers.RetryAfter = resetAfterValue;
    }

    private sealed record TokenRecord(string Hash, string Salt, DateTime ExpiresUtc, DateTime IssuedUtc);
}

public sealed class WebhookSubscribeRequest { public string CallbackUrl { get; init; } = ""; public string[]? Events { get; init; } }
