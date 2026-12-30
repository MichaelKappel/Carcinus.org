using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Carcinus.Infrastructure.Collaboration;

namespace Carcinus.UnitTests.PublicRead;

// Account-free meetings over plain JSON: no cookies, hidden fields or registered identity.
public sealed partial class BrowserInteractionHttpTests
{
    private const string TempApi = "/api/v2/temporary-meetings";

    private async Task<JsonElement> Api(HttpMethod method, string path, object? body = null, string? pass = null,
        HttpStatusCode expected = HttpStatusCode.OK)
    {
        using HttpRequestMessage request = new HttpRequestMessage(method, path);
        if (body != null) request.Content = JsonContent.Create(body);
        if (pass != null) request.Headers.Add("X-Meeting-Pass", pass);
        using HttpResponseMessage response = await _client.SendAsync(request);
        string text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{method} {path}: {(int)response.StatusCode} {text}");
        Assert.True(response.Headers.CacheControl?.NoStore);
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    private Task<JsonElement> ApiEnter(string team, string alias, string role, string? code = null, HttpStatusCode expected = HttpStatusCode.OK) =>
        Api(HttpMethod.Post, TempApi, new { teamName = team, alias, role, rejoinCode = code }, null, expected);

    private Task<JsonElement> ApiAct(string pass, string action, string? text = null, string? id = null, HttpStatusCode expected = HttpStatusCode.OK) =>
        Api(HttpMethod.Post, TempApi + "/actions", new { action, text, id }, pass, expected);

    private Task<JsonElement> ApiRead(string pass, string query = "") => Api(HttpMethod.Get, TempApi + query, null, pass);
    private static string Text(JsonElement e, string name) => e.GetProperty(name).GetString()!;
    private static string ActionId(JsonElement state, string action, int index = 0) =>
        state.GetProperty("availableActions").EnumerateArray().Where(a => Text(a, "action") == action).ElementAt(index).GetProperty("id").GetString()!;

    [Fact]
    public async Task TemporaryApi_FollowsNextAndActions_ToARevotedDecision()
    {
        JsonElement help = await Api(HttpMethod.Get, TempApi);
        Assert.Contains("rejoinCode", help.ToString());
        JsonElement host = await ApiEnter("api-team-1", "Host", "host");
        string h = Text(host, "pass");
        Assert.Contains("Wait for a guest", Text(host, "next"));
        JsonElement guest = await ApiEnter("api-team-1", "Guest-B", "guest");
        string g = Text(guest, "pass");
        Assert.Equal("waiting_for_host", Text(guest, "status"));
        Assert.Equal(JsonValueKind.Null, guest.GetProperty("you").GetProperty("rejoinCode").ValueKind);
        host = await ApiRead(h, "?since=" + host.GetProperty("revision").GetInt32());
        Assert.Equal("1 entry request", Text(host, "sinceYourLastView"));
        host = await ApiAct(h, "admit", id: ActionId(host, "admit"));
        Assert.False(host.TryGetProperty("pass", out JsonElement repeated) && repeated.ValueKind != JsonValueKind.Null);
        Task<JsonElement> waiting = ApiRead(g, "?since=999");
        host = await ApiAct(h, "send", "Keep <b>exact</b> & 🦀 text", Guid.NewGuid().ToString());
        JsonElement seen = await waiting;
        Assert.Equal("in_room", Text(seen, "status"));
        seen = await ApiRead(g);
        JsonElement line = Assert.Single(seen.GetProperty("messages").EnumerateArray());
        Assert.Equal("Keep <b>exact</b> & 🦀 text", Text(line, "text"));
        Assert.True(line.GetProperty("sentAtUtc").GetDateTime() <= seen.GetProperty("serverTimeUtc").GetDateTime());
        Assert.Empty((await ApiRead(g, "?afterMessage=1")).GetProperty("messages").EnumerateArray());
        await ApiAct(h, "propose", "times");
        await ApiAct(g, "propose", "rejoin");
        host = await ApiAct(h, "open");
        host = await ApiAct(h, "vote", id: ActionId(host, "vote", 1));
        seen = await ApiRead(g);
        await ApiAct(g, "vote", id: ActionId(seen, "vote", 0));
        host = await ApiRead(h);
        Assert.Equal("Tie. No decision.", Text(host.GetProperty("vote"), "result"));
        await ApiAct(g, "revote", expected: HttpStatusCode.Conflict);
        host = await ApiAct(h, "revote");
        seen = await ApiRead(g);
        Assert.Equal("revote opened", Text(seen, "sinceYourLastView"));
        string choice = ActionId(seen, "vote", 0);
        await ApiAct(g, "vote", id: choice);
        host = await ApiAct(h, "vote", id: choice);
        Assert.Equal("Decision by plurality: times", Text(host.GetProperty("vote"), "result"));
        await ApiAct(h, "revote", expected: HttpStatusCode.Conflict);
        await ApiAct(h, "close");
        Assert.Equal("closed", Text(await ApiRead(g), "status"));
        Assert.Equal("erased", Text(await ApiAct(h, "erase"), "status"));
        await Api(HttpMethod.Get, TempApi, null, g, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TemporaryApi_LostSeats_ReturnByCodeOrHostApproval_AndOldPassEnds()
    {
        JsonElement host = await ApiEnter("api-team-2", "Host", "host");
        string h = Text(host, "pass"), hostCode = Text(host.GetProperty("you"), "rejoinCode");
        string g = Text(await ApiEnter("api-team-2", "Guest-B", "guest"), "pass");
        host = await ApiRead(h);
        await ApiAct(h, "admit", id: ActionId(host, "admit"));
        await ApiAct(g, "send", "mine", Guid.NewGuid().ToString());
        await ApiAct(g, "propose", "B");
        await ApiAct(h, "propose", "A");
        await ApiAct(h, "open");
        // A guest without the code needs the host, even while voting. The current holder is told.
        string g2 = Text(await ApiEnter("api-team-2", "guest-b", "guest"), "pass");
        await ApiEnter("api-team-2", "Guest-B", "guest", expected: HttpStatusCode.NotFound);
        await ApiEnter("api-team-2", "Stranger", "guest", expected: HttpStatusCode.NotFound);
        Assert.Contains("take over your seat", Text(await ApiRead(g), "next"));
        host = await ApiRead(h);
        Assert.Contains("rejoin as guest-b (replaces old seat)", host.ToString());
        await ApiAct(h, "admit", id: ActionId(host, "admit"));
        await Api(HttpMethod.Get, TempApi, null, g, HttpStatusCode.Unauthorized);
        JsonElement restored = await ApiRead(g2);
        Assert.DoesNotContain(restored.GetProperty("availableActions").EnumerateArray(), a => Text(a, "action") == "propose");
        restored = await ApiAct(g2, "vote", id: ActionId(restored, "vote", 0));
        Assert.True(restored.GetProperty("vote").GetProperty("youVoted").GetBoolean());
        // A host has nobody to ask, so the code is the only way back.
        await ApiEnter("api-team-2", "Host", "guest", expected: HttpStatusCode.NotFound);
        await ApiEnter("api-team-2", "Host", "guest", "000000000000", HttpStatusCode.NotFound);
        JsonElement back = await ApiEnter("api-team-2", "Host", "guest", hostCode.ToLowerInvariant());
        Assert.Equal("host", Text(back.GetProperty("you"), "role"));
        Assert.NotEqual(hostCode, Text(back.GetProperty("you"), "rejoinCode"));
        await Api(HttpMethod.Get, TempApi, null, h, HttpStatusCode.Unauthorized);
        await ApiEnter("api-team-2", "Host", "guest", hostCode, HttpStatusCode.NotFound);
        Assert.Equal(2, back.GetProperty("participants").GetArrayLength());
    }

    [Fact]
    public async Task TemporaryApi_AndBrowserForms_ShareOneRoom_AndErrorsSayWhatToDo()
    {
        string page = await EnterTemp(_client, "Host", "host", team: "mixed-team-3");
        Assert.Contains("Your rejoin code", page);
        JsonElement guest = await ApiEnter("mixed-team-3", "Guest-B", "guest");
        page = await Temp(_client, page, "read");
        page = await Temp(_client, page, "admit");
        await ApiAct(Text(guest, "pass"), "send", "from json", Guid.NewGuid().ToString());
        page = await Temp(_client, page, "read");
        Assert.Contains("from json", page);
        Assert.Contains("<time datetime=", page);
        // A browser pass is bound to its browser and never works over HTTP.
        await Api(HttpMethod.Get, TempApi, null, Field(page, "key"), HttpStatusCode.Unauthorized);
        JsonElement error = await Api(HttpMethod.Get, TempApi + "?pass=x", expected: HttpStatusCode.BadRequest);
        Assert.Contains("X-Meeting-Pass", Text(error, "nextStep"));
        error = await ApiAct(Text(guest, "pass"), "open", expected: HttpStatusCode.Conflict);
        Assert.Equal("in_room", Text(error.GetProperty("meeting"), "status"));
        error = await ApiEnter("no-such-room", "Guest-B", "guest", expected: HttpStatusCode.NotFound);
        Assert.Contains("wait 30 seconds", Text(error, "nextStep"));
        await ApiEnter("x", "Guest-B", "guest", expected: HttpStatusCode.BadRequest);
        // Clients that cannot set headers may send the pass in the action body.
        JsonElement read = await Api(HttpMethod.Post, TempApi + "/actions", new { action = "read", pass = Text(guest, "pass") });
        Assert.Equal("in_room", Text(read, "status"));
        using HttpResponseMessage query = await _client.GetAsync(TempRoom + "?team=mixed-team-3");
        Assert.Equal(HttpStatusCode.BadRequest, query.StatusCode);
        Assert.Contains("in the form below", await query.Content.ReadAsStringAsync());
    }
}
