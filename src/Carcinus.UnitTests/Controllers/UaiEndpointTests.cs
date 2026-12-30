using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Carcinus.Application.PublicRead;
using Carcinus.Domain.Uai;
using Carcinus.Web.Controllers;
using Carcinus.Web.Controllers.Api;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Carcinus.UnitTests.Controllers;

public sealed class UaiEndpointTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    private static UaiEnvelope Message(string profile, object? body = null) => new()
    {
        UaiVersion = "1.0", Profile = profile, MessageId = "m-1", Source = new UaiEntity { Type = "agent", Id = "caller", Uri = "https://example.com/private" },
        Body = JsonSerializer.SerializeToElement(body ?? new { })
    };

    private static (int Status, JsonElement Envelope) Send(UaiEnvelope message) => Read(new UaiExchangeController().Exchange(message));
    private static (int Status, JsonElement Envelope) Read(IActionResult result)
    {
        ObjectResult answer = (ObjectResult)result;
        return (answer.StatusCode ?? 200, JsonSerializer.SerializeToElement(answer.Value, Web));
    }

    [Fact]
    public void Exchange_NamesTheFieldThatIsWrong()
    {
        foreach ((string path, Action<UaiEnvelope> spoil) in new (string, Action<UaiEnvelope>)[]
        {
            ("uai_version", m => m.UaiVersion = "2.0"), ("profile", m => m.Profile = " "), ("message_id", m => m.MessageId = ""),
            ("message_id", m => m.MessageId = new string('m', 257)), ("source.id", m => m.Source = null), ("source.id", m => m.Source!.Id = new string('s', 257))
        })
        {
            UaiEnvelope message = Message(UaiProfiles.IntentRequest);
            spoil(message);
            (int status, JsonElement envelope) = Send(message);
            Assert.Equal(400, status);
            Assert.Equal(path, envelope.GetProperty("body").GetProperty("error").GetProperty("path").GetString());
        }
        Assert.Equal(404, Send(Message("nobody.knows.v1")).Status);
    }

    // An envelope is only read. Whoever sends one must not believe that something was done or kept.
    [Fact]
    public void Exchange_SaysThatNothingWasDoneOrStored()
    {
        Assert.Equal("not_executed", Send(Message(UaiProfiles.IntentRequest, new { intent = "delete-everything" })).Envelope.GetProperty("body").GetProperty("status").GetString());
        Assert.Equal("not_supported", Send(Message(UaiProfiles.TaskStatus)).Envelope.GetProperty("body").GetProperty("status").GetString());
        foreach (string profile in new[] { UaiProfiles.IntentResponse, UaiProfiles.ConformanceResult, UaiProfiles.Error })
        {
            JsonElement body = Send(Message(profile)).Envelope.GetProperty("body");
            Assert.False(body.GetProperty("persisted").GetBoolean());
            Assert.Equal("untrusted_declaration", body.GetProperty("authority").GetString());
        }
    }

    [Fact]
    public void Exchange_TrustsNoClaimAndRepeatsNoPrivateMetadata()
    {
        UaiEnvelope signed = Message(UaiProfiles.IntentRequest);
        signed.Trust = new UaiTrust { Channel = "public-web", Scheme = "did", VerificationStatus = "verified" };
        Assert.Equal(403, Send(signed).Status);

        UaiEnvelope message = Message(UaiProfiles.IntentRequest, new { intent = "deploy-site" });
        message.Conversation = new UaiConversation { ConversationId = "conversation-secret", Traceparent = "trace-secret" };
        (int status, JsonElement envelope) = Send(message);
        Assert.Equal(200, status);
        Assert.Equal("route_required", envelope.GetProperty("body").GetProperty("status").GetString());
        string text = envelope.GetRawText();
        Assert.DoesNotContain("conversation-secret", text);
        Assert.DoesNotContain("trace-secret", text);
        Assert.DoesNotContain("example.com", text);
    }

    [Fact]
    public void Checksum_CanBeReproducedByAnyoneWhoFollowsTheStandard()
    {
        (_, JsonElement envelope) = Send(Message(UaiProfiles.IntentRequest, new { intent = "Côté <b>\"it's\"</b> & 日本語 🦀 + \u0001", subject = "line\nbreak\\" }));
        JsonElement integrity = envelope.GetProperty("integrity");
        Assert.Equal("jcs", integrity.GetProperty("canonicalization").GetString());
        Dictionary<string, JsonElement> rest = envelope.EnumerateObject().Where(p => p.Name != "integrity").ToDictionary(p => p.Name, p => p.Value);
        string canonical = Canonical(JsonSerializer.SerializeToElement(rest));
        Assert.Contains("Côté <b>", canonical);
        Assert.Equal("sha256:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical))).ToLowerInvariant(), integrity.GetProperty("checksum").GetString());
    }

    // Written from RFC 8785, not from the code under test.
    private static string Canonical(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Object => "{" + string.Join(",", e.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal).Select(p => Quoted(p.Name) + ":" + Canonical(p.Value))) + "}",
        JsonValueKind.Array => "[" + string.Join(",", e.EnumerateArray().Select(Canonical)) + "]",
        JsonValueKind.String => Quoted(e.GetString()!),
        _ => e.GetRawText()
    };
    private static string Quoted(string s) => "\"" + string.Concat(s.Select(c => c switch { '"' => "\\\"", '\\' => "\\\\", '\n' => "\\n", '\r' => "\\r", '\t' => "\\t", '\b' => "\\b", '\f' => "\\f", < ' ' => $"\\u{(int)c:x4}", _ => c.ToString() })) + "\"";

    private static async Task<IActionResult> AgentsMd(string markdown)
    {
        PublicReadService reads = new PublicReadService(new OneSite(markdown), null!, PublicReadService.ParseOrigin(null));
        UaiPublicController controller = new UaiPublicController(null!, null!, null!) { ControllerContext = new() { HttpContext = new DefaultHttpContext() } };
        return await controller.GetAgentsMd("one-agent", reads, default);
    }

    [Fact]
    public async Task AgentsMd_WithholdsKeysAndNothingElse()
    {
        // "task-based" and "risk-free" contain "sk-", and a guide may explain a Bearer header.
        const string guide = "# Guide\nTask-based, risk-free desk-work. Send Authorization: Bearer {key}.";
        Assert.Equal(guide, (await AgentsMd(guide) as ContentResult)?.Content);
        foreach (string leak in new[] { "-----BEGIN RSA PRIVATE KEY-----", "ghp_0123456789abcdefghijABCDEFGHIJ012345", "password: hunter2hunter2" })
            Assert.Equal(404, (await AgentsMd("# Guide\n" + leak) as ObjectResult)?.StatusCode);
    }

    [Fact]
    public async Task Deploy_AnswersABadBodyInsteadOfFailing()
    {
        UaiPublicController controller = new UaiPublicController(null!, null!, null!);
        foreach ((object body, string path) in new (object, string)[]
        {
            (new { slug = 5 }, "body"), (new { title = "T", htmlTemplate = "<p>x</p>" }, "body.slug"), (new { slug = "one-agent", htmlTemplate = "<p>x</p>" }, "body.title"),
            (new { slug = "one-agent", title = "T" }, "body.htmlTemplate"), (new { slug = "Not A Name", title = "T", htmlTemplate = "<p>x</p>" }, "body")
        })
        {
            (int status, JsonElement envelope) = Read(await controller.Deploy(Message(UaiProfiles.Deployment, body), PublicReadService.ParseOrigin(null), default));
            Assert.Equal(400, status);
            Assert.Equal(path, envelope.GetProperty("body").GetProperty("error").GetProperty("path").GetString());
        }
        Assert.Equal(404, Read(await controller.Deploy(Message(UaiProfiles.IntentRequest), PublicReadService.ParseOrigin(null), default)).Status);
    }

    private sealed class OneSite(string markdown) : IPublicSiteReadRepository
    {
        public Task<IReadOnlyList<PublicSiteContentCandidate>> FindContentAsync(string slug, CancellationToken ct) => Task.FromResult<IReadOnlyList<PublicSiteContentCandidate>>(
            [new(new PublicSiteCandidate(slug, "One", null, DateTime.UtcNow, true), "<p>One</p>", markdown)]);
        public Task<IReadOnlyList<PublicSiteCandidate>> ListAsync(int offset, int count, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PublicSiteCandidate>> FindAsync(string slug, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PublicSiteCandidate>> SearchAsync(string term, int count, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PublicSiteCandidate>> ChangedAsync(DateTime since, int count, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<PublicSiteCandidate>> NewestAsync(DateTime since, int count, CancellationToken ct) => throw new NotSupportedException();
    }
}
