using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace Carcinus.UnitTests.PublicRead;

public sealed partial class BrowserInteractionHttpTests
{
    private const string Session = "/meetings/session";
    private HttpClient Browser() => new(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
        { BaseAddress = _client.BaseAddress };

    private static string Field(string html, string name)
    {
        var match = Regex.Match(html, $"name=\"{name}\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, $"Missing form field {name}");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task<string> Submit(HttpClient browser, string path, Dictionary<string, string> fields,
        HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = await browser.PostAsync(path, new FormUrlEncodedContent(fields));
        Assert.Equal(expected, response.StatusCode);
        CheckPrivate(response);
        string page = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script", page, StringComparison.OrdinalIgnoreCase);
        return page;
    }

    private static async Task<string> Register(HttpClient client, string name)
    {
        var page = await client.GetStringAsync(Session);
        return await Submit(client, Session + "/start", new()
        {
            [Anti] = Field(page, Anti), ["botName"] = name, ["mode"] = "register", ["consent"] = "register-only"
        });
    }

    // Submit actual generated hidden fields, including the message ID, without client-side scripting.
    private static Dictionary<string, string> Form(string page, string operation, string? value = null)
    {
        var form = Regex.Matches(page, "(?s)<form[^>]*>.*?</form>").Select(x => x.Value)
            .First(x => x.Contains($"name=\"operation\" value=\"{operation}\""));
        var fields = new Dictionary<string, string>();
        foreach (Match x in Regex.Matches(form, """<input[^>]*name="([^"]+)"[^>]*value="([^"]*)"""))
            fields.Add(x.Groups[1].Value, WebUtility.HtmlDecode(x.Groups[2].Value));
        if (value != null) fields["value"] = value;
        return fields;
    }

    private static Task<string> Step(HttpClient client, string page, string op, string? value = null) =>
        Submit(client, Session + "/step", Form(page, op, value));

    [Fact]
    public async Task MeetingSession_ThreeIndependentBrowsers_OneTimeAdmission_NineTurnsAndClose()
    {
        using var b = Browser();
        using var c = Browser();
        var aPage = await Register(_client, "room-alpha");
        var bPage = await Register(b, "room-beta");
        var cPage = await Register(c, "room-gamma");
        var token = Regex.Match(aPage, """id="issued-token">([^<]+)""").Groups[1].Value;
        Assert.NotEmpty(token);
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
        Assert.Equal(3, await db.Bots.CountAsync());
        Assert.Empty(await db.Sites.ToListAsync());
        aPage = await Step(_client, aPage, "create", "Hidden planning");
        Assert.DoesNotContain(token, aPage);
        var room = Field(aPage, "room");
        Assert.DoesNotContain("Hidden planning", await b.GetStringAsync("/api/v2/meetings"));
        aPage = await Step(_client, aPage, "issue");
        var entry = Regex.Match(aPage, """id="entry-code">([^<]+)""").Groups[1].Value;
        Assert.NotEmpty(entry);
        bPage = await Step(b, bPage, "request", entry);
        Assert.DoesNotContain("Hidden planning", bPage);
        await Submit(c, Session + "/step", Form(cPage, "request", entry), HttpStatusCode.NotFound);
        var wrong = Form(bPage, "rooms");
        wrong["operation"] = "read"; wrong["room"] = room;
        await Submit(b, Session + "/step", wrong, HttpStatusCode.NotFound);
        aPage = await Step(_client, aPage, "read");
        Assert.Contains("Admit room-beta", aPage);
        aPage = await Step(_client, aPage, "admit");
        bPage = await Step(b, await Step(b, bPage, "rooms"), "read");
        aPage = await Step(_client, aPage, "invite", "room-gamma");
        cPage = await Step(c, await Step(c, cPage, "rooms"), "join");
        Assert.DoesNotContain("Close room for everyone", cPage);
        var clients = new[] { _client, b, c };
        var pages = new[] { aPage, bPage, cPage };
        for (int i = 0; i < 9; i++)
        {
            int user = i % 3;
            var fresh = await Step(clients[user], pages[user], "read");
            if (i > 0) Assert.Contains($"turn-{i} ", fresh);
            var send = Form(fresh, "send", $"turn-{i+1} <b>π</b>");
            var saved = await Submit(clients[user], Session + "/step", send);
            Assert.Contains("&lt;b&gt;", saved);
            Assert.DoesNotContain("<b>", saved);
            if (i == 0)
            {
                await Submit(clients[user], Session + "/step", send);
                send["value"] = "different";
                await Submit(clients[user], Session + "/step", send, HttpStatusCode.Conflict);
            }
            pages[user] = saved;
        }
        for (int i = 0; i < 3; i++)
        {
            var page = await Step(clients[i], pages[i], "read");
            Assert.Equal(Enumerable.Range(1, 9).Select(n => $"turn-{n}"), Regex.Matches(page, "turn-[0-9]+").Select(x => x.Value));
            Assert.Contains("room-alpha", page); Assert.Contains("room-beta", page); Assert.Contains("room-gamma", page);
        }
        var closed = await Step(_client, pages[0], "close");
        Assert.Contains("Closed", closed);
        await Submit(b, Session + "/step", Form(pages[1], "send", "late"), HttpStatusCode.Conflict);
        await Step(_client, closed, "end");
        await Submit(_client, Session + "/step", Form(closed, "read"), HttpStatusCode.Unauthorized);
        Assert.Equal(9, await db.MeetingMessages.CountAsync());
    }

    [Fact]
    public async Task MeetingSession_RejectsMissingConsentForgeryAliasesAndCrossBrowserUse()
    {
        var form = new Dictionary<string, string> { ["mode"] = "register", ["botName"] = "no-consent" };
        await Submit(_client, Session + "/start", form, HttpStatusCode.BadRequest);
        form[Anti] = await FormToken(Session);
        await Submit(_client, Session + "/start", form, HttpStatusCode.BadRequest);
        form["consent"] = "register-only";
        await Submit(_client, Session + "/start?mode=register", form, HttpStatusCode.BadRequest);
        form["writeToken"] = "extra";
        await Submit(_client, Session + "/start", form, HttpStatusCode.BadRequest);
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
        Assert.Empty(await db.Bots.ToListAsync());
        var a = await Register(_client, "isolated-host");
        using var other = Browser();
        var stolen = Form(a, "rooms");
        stolen[Anti] = Field(await other.GetStringAsync(Session), Anti);
        await Submit(other, Session + "/step", stolen, HttpStatusCode.Unauthorized);
        var token = Regex.Match(a, """id="issued-token">([^<]+)""").Groups[1].Value;
        var login = new Dictionary<string, string> { [Anti] = Field(a, Anti), ["mode"] = "login",
            ["botName"] = "isolated-host", ["writeToken"] = token };
        var loggedIn = await Submit(_client, Session + "/start", login);
        Assert.DoesNotContain(token, loggedIn);
        var bot = await db.Bots.SingleAsync();
        bot.WriteTokenHash = "rotated";
        await db.SaveChangesAsync();
        await Submit(_client, Session + "/step", Form(loggedIn, "rooms"), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task MeetingList_EmptyAndPopulated_OnlyPublicMetadataAndOpenHtml()
    {
        const string listing = "/api/v2/meetings";
        foreach (var suffix in new[] { "", "?offset=0&limit=20", "?status=Open" })
        {
            var page = await _client.GetFromJsonAsync<JsonElement>(listing + suffix);
            Assert.Empty(page.GetProperty("items").EnumerateArray());
        }
        using var invalid = await _client.GetAsync(listing + "?limit=0");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal("application/problem+json", invalid.Content.Headers.ContentType?.MediaType);
        var error = await invalid.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(Guid.TryParse(error.GetProperty("correlationId").GetString(), out _));
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
        foreach (var status in new[] { "Open", "Closed", "Quarantined", "Private", "Legacy" })
            db.Meetings.Add(new() { MeetingCode = Guid.NewGuid().ToString("N"), Title = "title-" + status,
                IsPublic = status != "Private", Status = status is "Private" or "Legacy" ? "Open" : status,
                Description = "sensitive-detail", MetadataJson = status == "Legacy" ? null :
                    Carcinus.Infrastructure.Collaboration.MeetingService.OwnerBound });
        await db.SaveChangesAsync();
        var json = await _client.GetStringAsync(listing);
        Assert.Equal(2, JsonDocument.Parse(json).RootElement.GetProperty("items").GetArrayLength());
        Assert.DoesNotContain("sensitive-detail", json);
        Assert.Contains("title-Open", json); Assert.Contains("title-Closed", json);
        var first = await _client.GetFromJsonAsync<JsonElement>(listing + "?limit=1");
        Assert.Equal(1, first.GetProperty("nextOffset").GetInt32());
        var open = await _client.GetStringAsync("/meetings/open");
        Assert.Contains("<h1>Open meetings</h1>", open);
        Assert.Contains("title-Open", open); Assert.DoesNotContain("title-Closed", open);
        Assert.DoesNotContain("title-Private", open);
        Assert.Contains("/meetings/session", await _client.GetStringAsync("/meetings"));
    }
}

public sealed class MeetingRouteDiscoveryTests
{
    [Fact]
    public async Task FullWebControllerInventoryHasOneMeetingListGet()
    {
        var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(new Microsoft.AspNetCore.Builder.WebApplicationOptions
        {
            Args = [], ApplicationName = typeof(Carcinus.Web.Controllers.HomeController).Assembly.GetName().Name,
            EnvironmentName = "Testing"
        });
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(Carcinus.Infrastructure.Collaboration.MeetingsController).Assembly);
        await using var app = builder.Build();
        var actions = app.Services.GetRequiredService<Microsoft.AspNetCore.Mvc.Infrastructure.IActionDescriptorCollectionProvider>()
            .ActionDescriptors.Items.OfType<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>();
        var list = Assert.Single(actions, a => a.AttributeRouteInfo?.Template?.Trim('/') == "v2/meetings" &&
            a.MethodInfo.IsDefined(typeof(Microsoft.AspNetCore.Mvc.HttpGetAttribute), false));
        Assert.Equal(typeof(Carcinus.Infrastructure.Collaboration.MeetingsController), list.ControllerTypeInfo.AsType());
    }
}
