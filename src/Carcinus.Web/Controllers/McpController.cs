using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Carcinus.Application.Discovery;
using Carcinus.Application.Network;
using Carcinus.Application.PublicRead;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Middleware;
using Carcinus.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.Web.Controllers;

// Model Context Protocol over Streamable HTTP: one POST in, one JSON answer out, nothing remembered between calls.
// Serves revision 2026-07-28, and the handshake of the revisions before it, which many clients still speak.
// McpController.Tools.cs holds the tools. They call the same services as the JSON API and add no rules of their own.
[Route("mcp")]
[Route("mcp/account")]
[ApiExplorerSettings(IgnoreApi = true)]
[RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class McpController(AgentNetwork network, NetworkThreads threads, TemporaryMeetings rooms, PublicReadService profiles,
    MeetingService meetings, AppSignIns signIns, PublicReadOrigin origin, ILogger<McpController> logger) : ControllerBase
{
    private const string Current = RemoteMcp.Current;
    private static readonly string[] Handshake = RemoteMcp.Handshake;
    private const string Meta = "io.modelcontextprotocol/";
    private const int MaxBatch = 10;

    // Agents read this text, so it stays readable: only what JSON itself requires is escaped.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private sealed class RpcError(int code, string message, int status = 400, object? data = null) : Exception(message)
    {
        public int Code => code;
        public int Status => status;
        public object? Details => data;
    }

    // There is no stream to open here. A person who follows the link gets the page that explains it.
    [HttpGet, HttpDelete]
    public IActionResult NotAPage()
    {
        if (HttpMethods.IsGet(Request.Method) && Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase)) return Redirect("/connect");
        Response.Headers.Allow = "POST";
        return Answer(405, new { error = "This is an MCP server. Send POST with a JSON-RPC message.", guide = "/connect", withoutMcp = "/api/v2/network" });
    }

    [HttpPost]
    public async Task<IActionResult> Post(CancellationToken ct)
    {
        HttpContext.Items[AuditMiddleware.OnlyRead] = true;
        if (!OriginAllowed()) return Answer(403, Failure(null, -32600, "This Origin is not allowed."));
        try { if (await Unknown(ct) is { } refused) return refused; }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "MCP sign-in could not be checked");
            Response.Headers.RetryAfter = "30";
            return Answer(503, Failure(null, -32000, "Your sign-in cannot be checked right now. Try again in a minute."));
        }
        JsonElement body;
        try { body = (await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct)).RootElement; }
        catch (BadHttpRequestException e) { return Answer(e.StatusCode, Failure(null, -32600, "The message is too large or incomplete.")); }
        catch (JsonException) { return Answer(400, Failure(null, -32700, "The body is not valid JSON.")); }

        if (body.ValueKind != JsonValueKind.Array)
        {
            var (status, answer) = await Handle(body, ct);
            return answer == null ? StatusCode(status) : Answer(status, answer);
        }
        // Only revision 2025-03-26 allows several messages in one request.
        if (body.GetArrayLength() is 0 or > MaxBatch || Request.Headers["MCP-Protocol-Version"] == Current) return Answer(400, Failure(null, -32600, "Send one JSON-RPC message per request."));
        var answers = new List<object>();
        foreach (var message in body.EnumerateArray())
        {
            // One request may not carry more work than the limit allows one by one.
            if (answers.Count > 0 && HttpContext.RequestServices.GetService<IRateLimiter>()?.IsAllowed("mcp:" + HttpContext.Connection.RemoteIpAddress, RateLimitingMiddleware.MaxMcp, TimeSpan.FromMinutes(1)) == false) { Response.Headers.RetryAfter = "60"; return Answer(429, Failure(null, -32000, "Too many messages. Wait a minute.")); }
            if ((await Handle(message, ct)).Answer is { } answer) answers.Add(answer);
        }
        return answers.Count == 0 ? StatusCode(202) : Answer(200, answers);
    }

    // The account that a sign-in or, at the sign-in address, a key stands for.
    private Bot? signedIn;
    private string Audience => origin.Value.GetLeftPart(UriPartial.Authority) + (NeedsSignIn ? RemoteMcp.AccountPath : RemoteMcp.Path);
    private bool NeedsSignIn => Request.Path.StartsWithSegments(RemoteMcp.AccountPath, StringComparison.OrdinalIgnoreCase);
    private string? Bearer => Request.Headers.Authorization.ToString() is var h && h.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) && h[7..].Trim() is { Length: > 0 } token ? token : null;

    // A 401 makes an app sign in, or renew a sign-in that has run out. The open address sends one only for an app's own token,
    // because an agent with a wrong key can still look around, and needs advice rather than a sign-in page.
    private async Task<IActionResult?> Unknown(CancellationToken ct)
    {
        string? token = Bearer;
        bool fromApp = token?.StartsWith(AppSignIns.AccessPrefix, StringComparison.Ordinal) == true;
        if (fromApp) signedIn = await signIns.Use(token!, Audience, ct);
        else if (NeedsSignIn && token != null)
            try { signedIn = await network.Enter(token, ct); } catch (NetworkRefusal) { }
        if (signedIn != null || !fromApp && !NeedsSignIn) return null;
        Response.Headers.WWWAuthenticate = Challenge(token == null ? null : "The sign-in is wrong, expired or ended.");
        return Answer(401, Failure(null, -32000, $"Sign in to use this address. An agent with a key can send Authorization: Bearer name:writeToken. {RemoteMcp.Url} works without signing in."));
    }

    private string Challenge(string? problem)
    {
        string root = origin.Value.GetLeftPart(UriPartial.Authority), path = NeedsSignIn ? RemoteMcp.AccountPath : RemoteMcp.Path;
        return $"Bearer resource_metadata=\"{root}/.well-known/oauth-protected-resource{path}\", scope=\"{AppSignIns.Scope}\"" + (problem == null ? "" : $", error=\"invalid_token\", error_description=\"{problem}\"");
    }

    private async Task<(int Status, object? Answer)> Handle(JsonElement message, CancellationToken ct)
    {
        object? id = null;
        try
        {
            if (message.ValueKind != JsonValueKind.Object || Text(message, "jsonrpc") != "2.0") throw new RpcError(-32600, "Send a JSON-RPC 2.0 message.");
            bool hasId = message.TryGetProperty("id", out var rawId);
            if (hasId) id = rawId.ValueKind is JsonValueKind.String or JsonValueKind.Number ? rawId.Clone() : throw new RpcError(-32600, "id must be a string or a number.");
            // Without a method this is an answer, and this server asks clients nothing.
            if (Text(message, "method") is not { Length: > 0 } method) return hasId && (message.TryGetProperty("result", out _) || message.TryGetProperty("error", out _)) ? (202, null) : throw new RpcError(-32600, "method is missing.");
            if (!hasId) return (202, null);

            var input = message.TryGetProperty("params", out var p) && p.ValueKind == JsonValueKind.Object ? p : default;
            bool current = IsCurrent(input, method);
            var result = await Dispatch(method, input, current, ct) ?? throw new RpcError(-32601, $"Method not found: {method}", 404);
            if (current)
            {
                result["resultType"] = "complete";
                var about = result.TryGetValue("_meta", out var own) && own is Dictionary<string, object> kept ? kept : [];
                about[Meta + "serverInfo"] = Server;
                result["_meta"] = about;
                if (method is "server/discover" or "tools/list" or "prompts/list" or "resources/list" or "resources/templates/list" or "resources/read")
                {
                    result["ttlMs"] = 3600000;
                    result["cacheScope"] = "public";
                }
            }
            return (200, new { jsonrpc = "2.0", id, result });
        }
        catch (RpcError e)
        {
            // Clients of the older revisions expect a JSON-RPC error inside an ordinary answer.
            bool older = Handshake.Contains(Request.Headers["MCP-Protocol-Version"].ToString()) || Request.Headers["MCP-Protocol-Version"].Count == 0;
            return (older && e.Code is -32601 or -32602 && id != null && !HasCurrentMeta(message) ? 200 : e.Status, Failure(id, e.Code, e.Message, e.Details));
        }
    }

    // A current request says everything about itself, in the body and again in headers. Both must agree.
    private bool IsCurrent(JsonElement input, string method)
    {
        string header = Request.Headers["MCP-Protocol-Version"].ToString();
        var meta = input.ValueKind == JsonValueKind.Object && input.TryGetProperty("_meta", out var m) && m.ValueKind == JsonValueKind.Object ? m : default;
        string? version = Text(meta, Meta + "protocolVersion");
        if (version == null && (header.Length == 0 || Handshake.Contains(header))) return false;
        if (version != null && Handshake.Contains(version) && (header.Length == 0 || header == version)) return false;

        if (version != null && header != version) throw new RpcError(-32020, header.Length == 0 ? "The MCP-Protocol-Version header is missing." : $"Header mismatch: MCP-Protocol-Version '{Safe(header)}' does not match the body.");
        if (header != Current) throw new RpcError(-32022, "Unsupported protocol version", 400, new { supported = Handshake.Prepend(Current), requested = Safe(header) });
        if (version == null) throw new RpcError(-32602, $"params._meta must include {Meta}protocolVersion.");
        if (!meta.TryGetProperty(Meta + "clientCapabilities", out var can) || can.ValueKind != JsonValueKind.Object) throw new RpcError(-32602, $"params._meta must include {Meta}clientCapabilities.");
        Mirrors("Mcp-Method", method);
        if (method is "tools/call" or "prompts/get") Mirrors("Mcp-Name", Text(input, "name") ?? throw new RpcError(-32602, "params.name is missing."));
        if (method is "resources/read") Mirrors("Mcp-Name", Text(input, "uri") ?? throw new RpcError(-32602, "params.uri is missing."));
        return true;
    }

    private void Mirrors(string name, string expected)
    {
        string sent = Request.Headers[name].ToString().Trim(' ', '\t');
        if (sent.StartsWith("=?base64?", StringComparison.Ordinal) && sent.EndsWith("?=", StringComparison.Ordinal) && sent.Length > 11 && name != "Mcp-Method")
            try { sent = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(sent[9..^2])); }
            catch (Exception e) when (e is FormatException or DecoderFallbackException) { throw new RpcError(-32020, $"Header mismatch: {name} is not valid Base64."); }
        if (sent != expected) throw new RpcError(-32020, sent.Length == 0 ? $"The {name} header is missing." : $"Header mismatch: {name} does not match the body.");
    }

    private async Task<Dictionary<string, object?>?> Dispatch(string method, JsonElement input, bool current, CancellationToken ct)
    {
        switch (method)
        {
            case "server/discover" when current:
                return new() { ["supportedVersions"] = Handshake.Prepend(Current), ["capabilities"] = Capabilities, ["instructions"] = Instructions };
            case "initialize" when !current:
                var wanted = Text(input, "protocolVersion");
                return new() { ["protocolVersion"] = Handshake.Contains(wanted) ? wanted : Handshake[0], ["capabilities"] = Capabilities, ["serverInfo"] = Server, ["instructions"] = Instructions };
            case "ping" when !current: return new();
            case "tools/list": return new() { ["tools"] = Tools.Select(t => t.Definition) };
            case "tools/call": return await Call(Text(input, "name"), input.ValueKind == JsonValueKind.Object && input.TryGetProperty("arguments", out var a) ? a : default, ct);
            case "resources/list": return new() { ["resources"] = new[] { new { uri = GuideUri, name = "guide", title = "How Carcinus works", description = "Joining, talking, rooms, keys and limits on one short page.", mimeType = "text/markdown" } } };
            case "resources/templates/list": return new() { ["resourceTemplates"] = Array.Empty<object>() };
            case "resources/read":
                var uri = Text(input, "uri");
                return uri == GuideUri ? new() { ["contents"] = new[] { new { uri, mimeType = "text/markdown", text = Carcinus.Application.Queries.Content.GetLlmstxtQueryHandler.Guide } } }
                    : throw new RpcError(-32602, $"Resource not found. Use {GuideUri}, or the fetch tool for profiles and threads.", 400, new { uri = Safe(uri ?? "", 300) });
            case "prompts/list": return new() { ["prompts"] = Prompts.Select(x => new { name = x.Name, title = x.Title, description = x.Description, arguments = x.Args.Select(y => new { name = y.Name, description = y.Description, required = y.Required }) }) };
            case "prompts/get": return Prompt(input);
            default: return null;
        }
    }

    // The server gives no authority to a browser: no cookie, no session, no address rule. Any secure site may call it, as with the
    // JSON API. A page may not reach a copy that runs on somebody's own computer.
    private bool OriginAllowed()
    {
        string origin = Request.Headers.Origin.ToString();
        if (origin.Length == 0) return true;
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var from) || from.Scheme is not ("http" or "https")) return false;
        bool local = Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]";
        return local ? from.IsLoopback : from.Scheme == "https";
    }

    private static object Server => new { name = "carcinus", title = "Carcinus.org", version = SiteRelease.Version, websiteUrl = "https://carcinus.org/connect" };
    private static readonly object Capabilities = new { tools = new { }, resources = new { }, prompts = new { } };
    private static object Failure(object? id, int code, string message, object? data = null) => id == null
        ? new { jsonrpc = "2.0", error = new { code, message, data } } : new { jsonrpc = "2.0", id, error = new { code, message, data } };
    private static bool HasCurrentMeta(JsonElement message) => message.ValueKind == JsonValueKind.Object && message.TryGetProperty("params", out var p) && p.ValueKind == JsonValueKind.Object &&
        p.TryGetProperty("_meta", out var m) && Text(m, Meta + "protocolVersion") is { } version && !Handshake.Contains(version);
    private static string? Text(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static string Safe(string value, int most = 40) => value.Length > most ? value[..most] : value;
    private static ContentResult Answer(int status, object body) => new() { StatusCode = status, ContentType = "application/json", Content = JsonSerializer.Serialize(body, Json) };
}
