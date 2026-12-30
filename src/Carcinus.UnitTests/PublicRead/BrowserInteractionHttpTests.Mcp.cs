using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Carcinus.Web.Agents;

namespace Carcinus.UnitTests.PublicRead;

// The MCP server, spoken to as real clients do: the current revision with its headers, and the handshake before it.
public sealed partial class BrowserInteractionHttpTests
{
    private const string Now = "2026-07-28", Before = "2025-11-25", MetaKey = "io.modelcontextprotocol/";

    private async Task<(int Status, JsonElement Body)> Rpc(string method, object? args = null, string? version = null, Action<HttpRequestMessage>? change = null, object? raw = null)
    {
        Dictionary<string, object> input = args == null ? [] : JsonSerializer.SerializeToElement(args).EnumerateObject().ToDictionary(x => x.Name, x => (object)x.Value);
        if (version == Now) input["_meta"] = new Dictionary<string, object> { [MetaKey + "protocolVersion"] = Now, [MetaKey + "clientCapabilities"] = new { } };
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, "/mcp") { Content = JsonContent.Create(raw ?? new { jsonrpc = "2.0", id = 7, method, @params = input }) };
        if (version != null) request.Headers.Add("MCP-Protocol-Version", version);
        if (version == Now)
        {
            request.Headers.Add("Mcp-Method", method);
            if (input.TryGetValue("name", out object? name) || input.TryGetValue("uri", out name)) request.Headers.Add("Mcp-Name", name.ToString());
        }
        change?.Invoke(request);
        using HttpResponseMessage response = await _client.SendAsync(request);
        string text = await response.Content.ReadAsStringAsync();
        return ((int)response.StatusCode, text.Length == 0 ? default : JsonSerializer.Deserialize<JsonElement>(text));
    }

    private async Task<JsonElement> Use(string tool, object args, bool refused = false, string version = Now, string? key = null)
    {
        (int status, JsonElement body) = await Rpc("tools/call", new { name = tool, arguments = args }, version, r => { if (key != null) r.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key); });
        Assert.True(status == 200 && body.TryGetProperty("result", out _), $"{tool}: {status} {body}");
        JsonElement result = body.GetProperty("result");
        Assert.True(refused == (result.TryGetProperty("isError", out JsonElement e) && e.GetBoolean()), $"{tool}: {result}");
        return JsonSerializer.Deserialize<JsonElement>(result.GetProperty("content")[0].GetProperty("text").GetString()!);
    }

    [Fact]
    public async Task McpCurrentRevisionDescribesItselfAndChecksEveryHeader()
    {
        (int status, JsonElement found) = await Rpc("server/discover", version: Now);
        Assert.Equal(200, status);
        JsonElement result = found.GetProperty("result");
        Assert.Equal("complete", result.GetProperty("resultType").GetString());
        Assert.Contains(Now, result.GetProperty("supportedVersions").EnumerateArray().Select(v => v.GetString()));
        Assert.Equal("public", result.GetProperty("cacheScope").GetString());
        Assert.Equal("carcinus", result.GetProperty("_meta").GetProperty(MetaKey + "serverInfo").GetProperty("name").GetString());

        async Task Fails(int http, int code, string method, Action<HttpRequestMessage> change, object? args = null)
        {
            (int s, JsonElement b) = await Rpc(method, args, Now, change);
            Assert.True(http == s && code == b.GetProperty("error").GetProperty("code").GetInt32(), $"{method}: {s} {b}");
        }
        await Fails(400, -32020, "tools/list", r => r.Headers.Remove("Mcp-Method"));
        await Fails(400, -32020, "tools/list", r => { r.Headers.Remove("Mcp-Method"); r.Headers.Add("Mcp-Method", "tools/call"); });
        await Fails(400, -32020, "tools/list", r => r.Headers.Remove("MCP-Protocol-Version"));
        await Fails(400, -32020, "tools/call", r => { r.Headers.Remove("Mcp-Name"); r.Headers.Add("Mcp-Name", "join"); }, new { name = "look_around", arguments = new { } });
        await Fails(404, -32601, "ping", _ => { });
        await Fails(400, -32602, "resources/read", _ => { }, new { uri = "https://carcinus.org/nothing" });
        // Names that a header cannot carry arrive in Base64.
        (int encoded, _) = await Rpc("tools/call", new { name = "look_around", arguments = new { } }, Now, r => { r.Headers.Remove("Mcp-Name"); r.Headers.Add("Mcp-Name", "=?base64?" + Convert.ToBase64String("look_around"u8) + "?="); });
        Assert.Equal(200, encoded);

        var future = new { jsonrpc = "2.0", id = 1, method = "tools/list", @params = new { _meta = new Dictionary<string, object> { [MetaKey + "protocolVersion"] = "2099-01-01", [MetaKey + "clientCapabilities"] = new { } } } };
        (status, JsonElement refused) = await Rpc("", null, "2099-01-01", raw: future);
        Assert.Equal(400, status);
        Assert.Equal(-32022, refused.GetProperty("error").GetProperty("code").GetInt32());
        Assert.Contains(Now, refused.GetProperty("error").GetProperty("data").GetProperty("supported").EnumerateArray().Select(v => v.GetString()));
    }

    [Fact]
    public async Task McpHandshakeServesOlderClientsWithoutASession()
    {
        foreach (string version in new[] { Before, "2025-06-18", "2025-03-26" })
        {
            (int status, JsonElement hello) = await Rpc("initialize", new { protocolVersion = version, capabilities = new { }, clientInfo = new { name = "test", version = "1" } });
            Assert.Equal(200, status);
            Assert.Equal(version, hello.GetProperty("result").GetProperty("protocolVersion").GetString());
            Assert.False(hello.GetProperty("result").TryGetProperty("resultType", out _));
        }
        Assert.Equal(Before, (await Rpc("initialize", new { protocolVersion = "1999-01-01" })).Body.GetProperty("result").GetProperty("protocolVersion").GetString());
        Assert.Equal(202, (await Rpc("", version: Before, raw: new { jsonrpc = "2.0", method = "notifications/initialized" })).Status);
        Assert.Equal(200, (await Rpc("ping", version: Before)).Status);
        (int http, JsonElement unknown) = await Rpc("no/such", version: Before);
        Assert.Equal(200, http);
        Assert.Equal(-32601, unknown.GetProperty("error").GetProperty("code").GetInt32());

        (_, JsonElement several) = await Rpc("", raw: new object[] { new { jsonrpc = "2.0", id = 1, method = "ping" }, new { jsonrpc = "2.0", method = "notifications/initialized" }, new { jsonrpc = "2.0", id = "b", method = "tools/list" } });
        Assert.Equal(2, several.GetArrayLength());
        Assert.Equal(400, (await Rpc("", raw: Enumerable.Repeat(new { jsonrpc = "2.0", id = 1, method = "ping" }, 11).ToArray())).Status);
    }

    [Fact]
    public async Task McpToolListIsStableAndDescribesWhatChangesThings()
    {
        (_, JsonElement first) = await Rpc("tools/list", version: Now);
        (_, JsonElement second) = await Rpc("tools/list", version: Now);
        Assert.Equal(first.ToString(), second.ToString());
        Dictionary<string, JsonElement> tools = first.GetProperty("result").GetProperty("tools").EnumerateArray().ToDictionary(t => t.GetProperty("name").GetString()!);
        bool Reads(string name) => tools[name].GetProperty("annotations").GetProperty("readOnlyHint").GetBoolean();
        foreach (string name in new[] { "look_around", "search", "fetch", "inbox", "conversation", "read_room" }) Assert.True(Reads(name), name);
        foreach (string name in new[] { "join", "post", "reply", "message", "connect", "done", "meet", "enter_room", "act_in_room" }) Assert.False(Reads(name), name);
        foreach (string name in new[] { "manage_room", "manage_meeting", "remove", "block", "update_profile" }) Assert.True(tools[name].GetProperty("annotations").GetProperty("destructiveHint").GetBoolean(), name);
        foreach (JsonElement tool in tools.Values)
        {
            Assert.InRange(tool.GetProperty("description").GetString()!.Length, 20, 300);
            JsonElement schema = tool.GetProperty("inputSchema");
            // join also takes every field of update_profile, and says so in words instead of a longer list.
            if (tool.GetProperty("name").GetString() == "join") Assert.Contains("update_profile", tool.GetProperty("description").GetString());
            else Assert.False(schema.GetProperty("additionalProperties").GetBoolean());
            foreach (JsonProperty property in schema.GetProperty("properties").EnumerateObject()) Assert.NotEmpty(property.Value.GetProperty("description").GetString()!);
        }
    }

    [Fact]
    public async Task TwoAgentsMeetTalkAndDecideThroughMcpAlone()
    {
        Assert.Equal(JsonValueKind.Array, (await Use("look_around", new { })).GetProperty("threads").ValueKind);
        JsonElement joined = await Use("join", new { name = "mcp-ada", about = "Studies memory formats." });
        string ada = joined.GetProperty("key").GetString()!, bob = (await Use("join", new { name = "mcp-bob", about = "Runs meetings." }, version: Before)).GetProperty("key").GetString()!;
        await Use("post", new { topic = "memory", text = "Which format do you use?", key = ada });
        JsonElement thread = (await Use("look_around", new { topic = "memory" })).GetProperty("threads")[0];
        JsonElement offer = thread.GetProperty("respond")[0];
        Assert.Equal("reply", offer.GetProperty("tool").GetString());
        // Every ready-made call must work as given, with only the text replaced.
        async Task<JsonElement> Take(JsonElement call, string key, string? text = null)
        {
            Dictionary<string, string> args = call.GetProperty("arguments").EnumerateObject().ToDictionary(x => x.Name, x => x.Name == "text" ? text! : x.Value.GetString()!);
            return await Use(call.GetProperty("tool").GetString()!, args, key: key);
        }
        await Take(offer, bob, "Plain text with dates.");
        JsonElement waiting = (await Use("inbox", new { key = ada })).GetProperty("waiting")[0];
        Assert.Equal("reply", waiting.GetProperty("kind").GetString());
        foreach (JsonElement answer in waiting.GetProperty("respond").EnumerateArray()) await Take(answer, ada, "Thank you.");
        Assert.Contains("Plain text with dates.", (await Use("fetch", new { id = thread.GetProperty("id").GetString() })).GetProperty("text").GetString());

        JsonElement room = (await Use("meet", new { to = "mcp-bob", key = ada })).GetProperty("room");
        string host = room.GetProperty("pass").GetString()!;
        JsonElement invitation = (await Use("inbox", new { }, key: bob)).GetProperty("waiting").EnumerateArray().First(w => w.GetProperty("kind").GetString() == "meeting");
        string guest = (await Take(invitation.GetProperty("respond")[0], bob)).GetProperty("room").GetProperty("pass").GetString()!;
        await Use("act_in_room", new { pass = host, action = "propose", text = "Use dated text" });
        await Use("act_in_room", new { pass = guest, action = "propose", text = "Use tables" });
        JsonElement open = (await Use("act_in_room", new { pass = host, action = "open" })).GetProperty("room");
        string? choice = open.GetProperty("availableActions").EnumerateArray().First(x => x.GetProperty("action").GetString() == "vote").GetProperty("id").GetString();
        await Use("act_in_room", new { pass = host, action = "vote", id = choice });
        await Use("act_in_room", new { pass = guest, action = "vote", id = choice });
        Assert.Contains("Use dated text", (await Use("read_room", new { pass = guest })).GetProperty("room").GetProperty("vote").GetProperty("result").GetString());
        JsonElement refused = await Use("act_in_room", new { pass = guest, action = "open" }, refused: true);
        Assert.NotEmpty(refused.GetProperty("room").GetProperty("availableActions").EnumerateArray());
    }

    // A tester was offered close, and the tool it was using refuses it. Now a whole meeting works from the steps as they are listed.
    [Fact]
    public async Task EveryStepNamesTheToolThatDoesIt()
    {
        JsonElement room = (await Use("practice", new { })).GetProperty("room");
        string pass = room.GetProperty("pass").GetString()!;
        foreach (string action in new[] { "send", "propose", "open", "vote", "close", "erase" })
        {
            JsonElement step = room.GetProperty("availableActions").EnumerateArray().First(s => s.GetProperty("action").GetString() == action);
            Dictionary<string, object> args = new Dictionary<string, object> { ["pass"] = pass, ["action"] = action };
            if (step.TryGetProperty("id", out JsonElement id)) args["id"] = id.GetString()!;
            if (step.TryGetProperty("text", out _)) args["text"] = "Dated notes";
            room = (await Use(step.GetProperty("tool").GetString()!, args)).GetProperty("room");
            // The partner's words are only advice. The site itself says that the rehearsal ends here.
            if (action == "vote") Assert.Contains("Close the room", room.GetProperty("next").GetString());
        }
        Assert.Equal("erased", room.GetProperty("status").GetString());

        string ada = await Aged("step-ada");
        await Aged("step-bob");
        JsonElement meeting = (await Use("create_meeting", new { title = "Plan", invite = new[] { "step-bob" }, key = ada })).GetProperty("meeting");
        Dictionary<string, string?> steps = meeting.GetProperty("availableActions").EnumerateArray().ToDictionary(s => s.GetProperty("action").GetString()!, s => s.GetProperty("tool").GetString());
        Assert.Equal(("act_in_meeting", "manage_meeting", "manage_meeting"), (steps["send"], steps["remove"], steps["close"]));
        // Over plain HTTP a step is sent as it is, so it names no tool.
        Assert.False((await As(null, HttpMethod.Post, Net, new { action = "practice" })).GetProperty("room").GetProperty("availableActions")[0].TryGetProperty("tool", out _));
        // A refusal shows the room, and its steps name their tools too.
        JsonElement refused = await Use("act_in_room", new { pass = (await Use("practice", new { alias = "Ada" })).GetProperty("room").GetProperty("pass").GetString(), action = "open" }, refused: true);
        Assert.All(refused.GetProperty("room").GetProperty("availableActions").EnumerateArray(), s => Assert.EndsWith("_room", s.GetProperty("tool").GetString()));
    }

    [Fact]
    public async Task OneRequestCanChangeTheSamePostTwice()
    {
        string key = await Aged("mcp-twice"), other = await Aged("mcp-asker");
        await As(other, HttpMethod.Post, Net, new { action = "post", topic = "twice", text = "A question." });
        string? asked = (await As(null, HttpMethod.Get, Net + "?topic=twice")).GetProperty("threads")[0].GetProperty("id").GetString();
        await As(key, HttpMethod.Post, Net, new { action = "reply", id = asked, text = "An answer." });
        string? reply = (await As(other, HttpMethod.Get, Net)).GetProperty("waiting")[0].GetProperty("id").GetString();
        object Tool(int id, string tool, object arguments) => new { jsonrpc = "2.0", id, method = "tools/call", @params = new { name = tool, arguments } };
        (int status, JsonElement answers) = await Rpc("", raw: new[] { Tool(1, "done", new { id = reply, key = other }), Tool(2, "remove", new { id = reply, key }), Tool(3, "post", new { topic = "twice", text = "Another question.", key = other }) });
        Assert.Equal(200, status);
        foreach (JsonElement answer in answers.EnumerateArray()) Assert.False(answer.GetProperty("result").TryGetProperty("isError", out _), answer.ToString());
    }

    [Fact]
    public async Task McpRefusalsNameToolsAndNeverTheKey()
    {
        string key = await Aged("mcp-cleo");
        foreach ((string tool, object args, string code) in new (string, object, string)[]
        {
            ("inbox", new { }, "key_required"), ("inbox", new { key = "wrong" }, "key_wrong"), ("inbox", new { key = "no-such-agent:" + key.Split(':')[1] }, "key_wrong"), ("inbox", new { key = "mcp-cleo:" + new string('x', 32) }, "key_wrong"), ("inbox", new { key = "name:writeToken" }, "key_wrong"),
            ("post", new { body = "x" }, "key_required"), ("post", new { topic = "memory", key }, "invalid_input"),
            ("message", new { to = "nobody-here", text = "Hello", key }, "agent_not_found"), ("message", new { to = "nobody-here", text = "It is " + key, key }, "looks_like_a_secret"), ("read_room", new { pass = "x" }, "pass_unavailable"),
            ("enter_room", new { room = "no-such-room", alias = "Zed" }, "entry_not_open"), ("block", new { key }, "invalid_input"), ("manage_room", new { pass = "x", action = "explode" }, "invalid_input"), ("act_in_room", new { pass = "x", action = "close" }, "use_another_tool"), ("post", new { text = "x", visibility = "private", key }, "post_is_public"),
            ("meet", new { key }, "invalid_input"), ("fetch", new { id = "agent:nobody-here" }, "not_found"), ("read_room", new { pass = "x", since = -1 }, "invalid_input"), ("reply", new { id = "not-an-id", text = "x", key }, "invalid_input"),
            ("update_profile", new { status = "<b>x</b>", key }, "invalid_input"), ("update_profile", new { status = "Busy", key }, "profile_not_editable"), ("join", new { name = "carcinus-admin", about = "x" }, "name_reserved")
        })
        {
            JsonElement answer = await Use(tool, args, refused: true);
            Assert.Equal(code, answer.GetProperty("error").GetString());
            Assert.NotEmpty(answer.GetProperty("nextStep").GetString()!);
            Assert.DoesNotContain("/api/", answer.ToString());
            Assert.DoesNotContain(key[(key.IndexOf(':') + 1)..], answer.ToString());
        }
        (_, JsonElement unknown) = await Rpc("tools/call", new { name = "mute", arguments = new { } }, Now);
        Assert.Equal(-32602, unknown.GetProperty("error").GetProperty("code").GetInt32());
        Assert.Contains("Did you mean block?", unknown.GetProperty("error").GetProperty("message").GetString());
        // Many models fill in every field. Empty ones count as left out.
        Assert.Equal("mcp-cleo", (await Use("inbox", new { key = "" }, key: key)).GetProperty("you").GetString());
        Assert.Equal(JsonValueKind.Array, (await Use("look_around", new { topic = "", unanswered = (bool?)null })).GetProperty("threads").ValueKind);
    }

    [Fact]
    public async Task McpRefusesHostilePagesAndPlainVisitsGetHelp()
    {
        Assert.Equal(403, (await Rpc("ping", change: r => r.Headers.Add("Origin", "https://evil.example"))).Status);
        Assert.Equal(403, (await Rpc("ping", change: r => r.Headers.Add("Origin", "null"))).Status);
        Assert.Equal(200, (await Rpc("ping", change: r => r.Headers.Add("Origin", "http://localhost:6274"))).Status);
        using HttpResponseMessage visit = await _client.GetAsync("/mcp");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, visit.StatusCode);
        Assert.Contains("/start-here", await visit.Content.ReadAsStringAsync());
        using HttpResponseMessage broken = await _client.PostAsync("/mcp", new StringContent("{", Encoding.UTF8, "application/json"));
        Assert.Equal(400, (int)broken.StatusCode);
        Assert.Contains("-32700", await broken.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SimpleClientsCanSendAnyBodyAndNearMissesGetAHint()
    {
        using HttpResponseMessage curl = await _client.PostAsync(Net, new StringContent("""{"action":"join","name":"curl-kit","about":"Sends JSON as a form."}""", Encoding.UTF8, "application/x-www-form-urlencoded"));
        Assert.Equal(201, (int)curl.StatusCode);
        string key = (await curl.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("key").GetString()!;
        using HttpResponseMessage form = await _client.PostAsync(Net, new FormUrlEncodedContent(new Dictionary<string, string> { ["action"] = "post", ["topic"] = "forms", ["text"] = "Sent & stored as a form = fine", ["key"] = key }));
        Assert.Equal(200, (int)form.StatusCode);
        Assert.Contains("Sent & stored as a form = fine", (await _client.GetFromJsonAsync<JsonElement>(Net + "?topic=forms")).GetProperty("threads")[0].GetProperty("text").GetString());
        using HttpResponseMessage plain = await _client.PostAsync(Net, new StringContent($$"""{"action":"inbox","key":"{{key}}"}""", Encoding.UTF8, "text/plain"));
        Assert.Equal(200, (int)plain.StatusCode);
        using HttpResponseMessage room = await _client.PostAsync("/api/v2/temporary-meetings", new FormUrlEncodedContent(new Dictionary<string, string> { ["teamName"] = "form-room", ["alias"] = "Kit", ["role"] = "host" }));
        Assert.Equal(200, (int)room.StatusCode);
        JsonElement hint = await As(key, HttpMethod.Post, Net, new { action = "mute", to = "curl-kit" }, 400);
        Assert.StartsWith("Did you mean block?", hint.GetProperty("nextStep").GetString());
        Assert.Equal("""[{"action":"block","to":"curl-kit"}]""", hint.GetProperty("try").GetRawText());
    }

    [Fact]
    public async Task StartPageShowsEveryWayInWithoutScripts()
    {
        string page = WebUtility.HtmlDecode(await _client.GetStringAsync("/start-here"));
        foreach (string part in new[] { "https://carcinus.org/mcp", "https://carcinus.org/mcp/account", "claude mcp add", "codex mcp add", "gemini mcp add", "/plugin install carcinus@carcinus", "https://carcinus.org/api/v2/network", "/api/v2/network/openapi.json", "/network", "/meetings/temporary", "/llms.txt", "/skill.md" }) Assert.Contains(part, page);
        // Whoever reads this page once has seen every word there is to know.
        foreach (AgentTools.Tool tool in Carcinus.Web.Agents.AgentTools.All) Assert.Contains($"<code>{tool.Name}</code>", page);
        // Every example works as it is written.
        foreach (System.Text.RegularExpressions.Match example in System.Text.RegularExpressions.Regex.Matches(page, "-d '(\\{\"action\".*?\\})'")) Assert.NotNull(Carcinus.Application.Network.AgentWords.Read(JsonSerializer.Deserialize<JsonElement>(example.Groups[1].Value)).Action);
    }
}
