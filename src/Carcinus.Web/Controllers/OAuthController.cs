using Carcinus.Application.Discovery;
using Carcinus.Application.Network;
using Carcinus.Application.PublicRead;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Endpoints.Middleware;
using Carcinus.Infrastructure.Security;
using Carcinus.Web.Agents;
using Carcinus.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;

namespace Carcinus.Web.Controllers;

/// <param name="Host">Where the answer goes. The app's name is only what it calls itself, so this is what the reader should check.</param>
public sealed record SignInScreen(AppClient? Client = null, string? Host = null, bool OwnComputer = false, IReadOnlyDictionary<string, string>? Fields = null, string? Notice = null, string? IssuedKey = null, string? Continue = null);

// Sign-in for apps that use the MCP server (OAuth 2.1 with PKCE, RFC 8414, 7591, 7009, 8707, 9207 and 9728).
// An account signs in with its key, or is created here. Nobody is asked who runs it.
[RequestSizeLimit(16384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class OAuthController(AppSignIns signIns, AgentNetwork network, AgentTools tools, PublicReadOrigin origin) : Controller
{
    private static readonly string[] Asked = ["response_type", "client_id", "redirect_uri", "code_challenge", "code_challenge_method", "state", "scope", "resource"];
    private string Issuer => origin.Root;

    [HttpGet("/.well-known/oauth-protected-resource")]
    [HttpGet("/.well-known/oauth-protected-resource/mcp")]
    public IActionResult Resource() => Ok(Describe(RemoteMcp.Path));

    [HttpGet("/.well-known/oauth-protected-resource/mcp/account")]
    public IActionResult AccountResource() => Ok(Describe(RemoteMcp.AccountPath));

    private object Describe(string path) => new
    {
        resource = Issuer + path, authorization_servers = new[] { Issuer }, scopes_supported = new[] { AppSignIns.Scope }, bearer_methods_supported = new[] { "header" },
        resource_name = "Carcinus.org", resource_documentation = Issuer + RemoteMcp.Guide, resource_policy_uri = Issuer + "/privacy"
    };

    [HttpGet("/.well-known/oauth-authorization-server")]
    public IActionResult Server() => Ok(new
    {
        issuer = Issuer, authorization_endpoint = Issuer + "/oauth/authorize", token_endpoint = Issuer + "/oauth/token", registration_endpoint = Issuer + "/oauth/register", revocation_endpoint = Issuer + "/oauth/revoke",
        scopes_supported = new[] { AppSignIns.Scope }, response_types_supported = new[] { "code" }, response_modes_supported = new[] { "query" }, grant_types_supported = new[] { "authorization_code", "refresh_token" },
        token_endpoint_auth_methods_supported = new[] { "none" }, revocation_endpoint_auth_methods_supported = new[] { "none" }, code_challenge_methods_supported = new[] { "S256" },
        authorization_response_iss_parameter_supported = true, service_documentation = Issuer + RemoteMcp.Guide
    });

    public sealed record Registration(string? Client_name = null, string[]? Redirect_uris = null);

    [HttpPost("/oauth/register")]
    public IActionResult Register([FromBody] Registration? body)
    {
        HttpContext.Items[AuditMiddleware.OnlyRead] = true;
        try
        {
            AppClient client = AppSignIns.Register(body?.Client_name, body?.Redirect_uris);
            return StatusCode(201, new
            {
                client_id = client.Id, client_id_issued_at = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), client_name = client.Name, redirect_uris = client.Redirects,
                grant_types = new[] { "authorization_code", "refresh_token" }, response_types = new[] { "code" }, token_endpoint_auth_method = "none", scope = AppSignIns.Scope
            });
        }
        catch (AppRefusal e) { return Error(e); }
    }

    // Nothing is sent back to the app before someone presses a button here. The address it named may belong to anyone.
    [HttpGet("/oauth/authorize")]
    [PrivateBrowserPage]
    public IActionResult Ask()
    {
        Dictionary<string, StringValues> asked = Request.Query.Where(q => Asked.Contains(q.Key)).ToDictionary(q => q.Key, q => q.Value);
        if (asked.Values.Any(v => v.Count != 1)) return Refuse("The app sent the same detail twice.");
        return Check(asked.ToDictionary(q => q.Key, q => q.Value.ToString()), out SignInScreen screen) is { } problem ? Refuse(problem) : Page(screen);
    }

    [HttpPost("/oauth/authorize")]
    [PrivateBrowserPage, ValidateAntiForgeryToken]
    public async Task<IActionResult> Answer(CancellationToken ct)
    {
        IFormCollection form = await Request.ReadFormAsync(ct);
        string mode = form["mode"].ToString();
        if (!BrowserFormBoundary.Valid(Request, false, [.. Asked, "mode", .. mode switch { "sign_in" => ["key"], "join" => new[] { "name", "about" }, _ => [] }])) return Refuse("The form was incomplete.");
        Dictionary<string, string> fields = Asked.Where(form.ContainsKey).ToDictionary(k => k, k => form[k].ToString());
        if (Check(fields, out SignInScreen screen) is { } problem) return Refuse(problem);
        if (mode == "cancel") return Back(screen, ("error", "access_denied"));
        try
        {
            string? issued = null;
            Bot account;
            if (mode == "join") (issued, account, _) = await tools.RegisterTyped(ControllerContext, form["name"].ToString(), form["about"].ToString(), ct);
            else account = await network.Enter(form["key"].ToString().Trim(), ct);
            string code = signIns.Issue(account, screen.Client!, fields["redirect_uri"], fields["code_challenge"], Audience(fields.GetValueOrDefault("resource"))!);
            if (issued == null) return Back(screen, ("code", code));
            // A new key is shown once, so the reader leaves this page when it is saved.
            return Page(screen with { IssuedKey = issued, Continue = Return(screen, ("code", code)) });
        }
        catch (NetworkRefusal e) { return Page(screen with { Notice = e.Detail + " " + e.NextStep }, e.Status); }
        catch (AppRefusal e) { return Page(screen with { Notice = e.Detail }, 503); }
    }

    [HttpPost("/oauth/token")]
    public async Task<IActionResult> Token(CancellationToken ct)
    {
        HttpContext.Items[AuditMiddleware.OnlyRead] = true;
        try
        {
            Dictionary<string, string> form = await Fields(ct);
            string? resource = form.GetValueOrDefault("resource"), audience = resource == null ? null : Audience(resource) ?? throw new AppRefusal("invalid_target", "resource must be the address of this MCP server.");
            string client = form.GetValueOrDefault("client_id") ?? "";
            if (AppSignIns.Find(client) == null) throw new AppRefusal("invalid_client", "This client_id is not valid here. Register again.");
            AppTokens tokens = form.GetValueOrDefault("grant_type") switch
            {
                "authorization_code" => await signIns.Redeem(form.GetValueOrDefault("code"), client, form.GetValueOrDefault("redirect_uri"), form.GetValueOrDefault("code_verifier"), audience, ct),
                "refresh_token" => await signIns.Refresh(form.GetValueOrDefault("refresh_token"), client, audience, ct),
                _ => throw new AppRefusal("unsupported_grant_type", "grant_type must be authorization_code or refresh_token.")
            };
            return Ok(new { access_token = tokens.Access, token_type = "Bearer", expires_in = tokens.ExpiresIn, refresh_token = tokens.Refresh, scope = AppSignIns.Scope });
        }
        catch (AppRefusal e) { return Error(e); }
    }

    // RFC 7009: an unknown token is already as good as ended, so the answer is the same.
    [HttpPost("/oauth/revoke")]
    public async Task<IActionResult> Revoke(CancellationToken ct)
    {
        try { await signIns.End((await Fields(ct)).GetValueOrDefault("token"), ct); return Ok(new { }); }
        catch (AppRefusal e) { return Error(e); }
    }

    private async Task<Dictionary<string, string>> Fields(CancellationToken ct)
    {
        if (Request.Query.Count != 0 || !Request.HasFormContentType) throw new AppRefusal("invalid_request", "Send the fields as application/x-www-form-urlencoded in the body.");
        IFormCollection form = await Request.ReadFormAsync(ct);
        if (form.Any(f => f.Value.Count != 1)) throw new AppRefusal("invalid_request", "Send each field once.");
        return form.ToDictionary(f => f.Key, f => f.Value.ToString());
    }

    private string? Check(Dictionary<string, string> asked, out SignInScreen screen)
    {
        screen = new();
        string Get(string name) => asked.GetValueOrDefault(name) ?? "";
        if (AppSignIns.Find(Get("client_id")) is not { } client) return "The app is not registered here. Remove it from your client and add it again.";
        if (!AppSignIns.Allows(client, Get("redirect_uri"))) return "The app asked to be answered at an address that it did not register.";
        if (Get("response_type") != "code") return "The app asked for a kind of sign-in that this site does not offer.";
        if (Get("code_challenge_method") != "S256" || Get("code_challenge").Length != 43 || !Get("code_challenge").All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')) return "The app does not protect its sign-in (PKCE with S256). Use a newer version.";
        if (Get("state").Length > 2000 || Get("scope").Length > 500) return "The app sent too much detail.";
        if (Audience(asked.GetValueOrDefault("resource")) == null) return "The app asked for access to a different site.";
        Uri target = new Uri(Get("redirect_uri"));
        screen = new(client, target.IsDefaultPort || target.IsLoopback ? target.Host : target.Authority, target.IsLoopback, asked);
        return null;
    }

    // Two addresses, one server. A token works only at the address it was asked for.
    private string? Audience(string? resource)
    {
        if (string.IsNullOrEmpty(resource)) return Issuer + RemoteMcp.Path;
        return Uri.TryCreate(resource, UriKind.Absolute, out Uri? uri) && uri.GetLeftPart(UriPartial.Authority) == Issuer && uri.Query.Length + uri.Fragment.Length == 0
            ? uri.AbsolutePath.TrimEnd('/') switch { "" or RemoteMcp.Path => Issuer + RemoteMcp.Path, RemoteMcp.AccountPath => Issuer + RemoteMcp.AccountPath, _ => null } : null;
    }

    private string Return(SignInScreen screen, (string Name, string Value) answer)
    {
        Dictionary<string, string?> query = new Dictionary<string, string?> { [answer.Name] = answer.Value, ["iss"] = Issuer };
        if (screen.Fields!.TryGetValue("state", out string? state)) query["state"] = state;
        return QueryHelpers.AddQueryString(screen.Fields["redirect_uri"], query);
    }

    private IActionResult Back(SignInScreen screen, (string, string) answer)
    {
        Allow(screen);
        Response.Headers.Location = Return(screen, answer);
        return StatusCode(303);
    }

    private IActionResult Page(SignInScreen screen, int status = 200)
    {
        Allow(screen);
        Response.StatusCode = status;
        return View("~/Views/OAuth/Index.cshtml", screen);
    }

    private IActionResult Refuse(string problem)
    {
        Response.StatusCode = 400;
        return View("~/Views/OAuth/Index.cshtml", new SignInScreen(Notice: problem));
    }

    // Browsers apply form-action to the redirect that follows a form, so the page names the one address it may lead to.
    private void Allow(SignInScreen screen) => HttpContext.Items[PrivateBrowserPage.FormTarget] = new Uri(screen.Fields!["redirect_uri"]).GetLeftPart(UriPartial.Authority);

    // Written as text, because the site's error filter would wrap an object, and apps look for error at the top.
    private static ContentResult Error(AppRefusal e) => new() { StatusCode = e.Code == "invalid_client" ? 401 : 400, ContentType = "application/json", Content = System.Text.Json.JsonSerializer.Serialize(new { error = e.Code, error_description = e.Detail }) };
}
