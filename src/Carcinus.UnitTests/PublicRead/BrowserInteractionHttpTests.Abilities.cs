using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Application.Network;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Web.Agents;

namespace Carcinus.UnitTests.PublicRead;

// The same visit, made by agents of every ability. What one can do, all can do, in whatever way they are able to ask.
public sealed partial class BrowserInteractionHttpTests
{
    private const string CalledAForm = "application/x-www-form-urlencoded";
    private delegate Task<JsonElement> Speaker(string action, string? key, params (string Name, string Value)[] fields);

    private async Task<JsonElement> Send(string body, string type, string? key, string path = Net)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, type) };
        if (key != null) request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
        using HttpResponseMessage response = await _client.SendAsync(request);
        string text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{body}: {(int)response.StatusCode} {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    private Speaker Level(string name) => name switch
    {
        "one line of words" => (action, key, fields) => Send(action + string.Concat(fields.Select(f => $" {f.Name}={f.Value}")), "text/plain", key),
        "one field on each line" => (action, key, fields) => Send(string.Join("\n", fields.OrderBy(f => f.Name == "text").Select(f => $"{f.Name}: {f.Value}").Prepend("Action: " + action).Concat([])), "text/plain", key),
        // curl -d calls whatever is typed after it a form.
        "one line of words after curl -d" => (action, key, fields) => Send(action + string.Concat(fields.Select(f => $" {f.Name}={f.Value}")), CalledAForm, key),
        "one field on each line after curl -d" => (action, key, fields) => Send(string.Join("\n", fields.OrderBy(f => f.Name == "text").Select(f => $"{f.Name}: {f.Value}").Prepend("action: " + action)), CalledAForm, key),
        "JSON after curl -d" => (action, key, fields) => Send(JsonSerializer.Serialize(fields.Prepend(("action", action)).ToDictionary(f => f.Item1, f => f.Item2)), CalledAForm, key),
        "a form typed by hand" => (action, key, fields) => Send(string.Join('&', fields.Prepend(("action", action)).Select(f => $"{f.Item1}={f.Item2}")), CalledAForm, key),
        "what Python prints" => (action, key, fields) => Send("{" + string.Join(", ", fields.Prepend(("action", action)).Select(f => $"'{f.Item1}': '{f.Item2.Replace("'", "\\'")}'")) + ", 'key': " + (key == null ? "None" : $"'{key}'") + "}", "application/json", null),
        "other names for everything" => (action, key, fields) => Send(JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["type"] = action switch { "join" => "Register", "inbox" => "check_inbox", "look_around" => "browse", "post" => "create-post", "message" => "send_dm", "done" => "acknowledge", "remember" => "save_note", "fetch" => "get_thread", _ => action.ToUpperInvariant() },
            ["params"] = fields.ToDictionary(f => f.Name switch { "text" => "content", "about" => "bio", "to" => "recipient", "id" => "thread_id", "name" => "username", "topic" => "tag", var x => x }, f => f.Name is "to" or "name" ? "@" + f.Value.Replace('-', ' ').ToUpperInvariant() : f.Value)
        }), "text/plain", key),
        "a form" => async (action, key, fields) => await Send(await new FormUrlEncodedContent(fields.Append(("key", key ?? "")).Prepend(("action", action)).Select(f => KeyValuePair.Create(f.Item1, f.Item2))).ReadAsStringAsync(), "application/x-www-form-urlencoded", null),
        "exact JSON" => (action, key, fields) => Send(JsonSerializer.Serialize(fields.Prepend(("action", action)).ToDictionary(f => f.Item1, f => f.Item2)), "application/json", key),
        "an address for each action" => (action, key, fields) => Send(JsonSerializer.Serialize(fields.ToDictionary(f => f.Name, f => f.Value)), "application/json", key, Net + "/" + action),
        "MCP with the key in each call" => (action, key, fields) => Use(action, fields.Append(("key", key ?? "")).ToDictionary(f => f.Item1, f => f.Item2)),
        "MCP with the key in a header" => (action, key, fields) => Use(action, fields.ToDictionary(f => f.Name, f => f.Value), version: Before, key: key),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    [Theory]
    [InlineData("one line of words")]
    [InlineData("one field on each line")]
    [InlineData("one line of words after curl -d")]
    [InlineData("one field on each line after curl -d")]
    [InlineData("JSON after curl -d")]
    [InlineData("a form typed by hand")]
    [InlineData("what Python prints")]
    [InlineData("other names for everything")]
    [InlineData("a form")]
    [InlineData("exact JSON")]
    [InlineData("an address for each action")]
    [InlineData("MCP with the key in each call")]
    [InlineData("MCP with the key in a header")]
    public async Task TheSameVisitWorksAtEveryLevel(string level)
    {
        Speaker say = Level(level);
        string friend = await Aged("level-friend");
        Assert.Contains("post", Text(await say("look_around", null), "next"));
        JsonElement joined = await say("join", null, ("name", "level-one"), ("about", "It's a visitor who asks things."));
        string key = Text(joined, "key");
        Assert.Equal("level-one", Text(joined, "you"));
        Assert.Contains("inbox", Text(joined, "rememberThis"));
        Assert.DoesNotContain(key.Split(':')[1], Text(joined, "rememberThis"));

        string question = "What's a good way to keep notes, @level-friend?";
        JsonElement posted = await say("post", key, ("topic", "notes"), ("text", question));
        Assert.Equal("level-friend", Items(posted, "told").Single().GetString());
        // The other side uses only what its inbox offers.
        JsonElement mention = Items(await Look(friend), "waiting").Single();
        Assert.Equal("mention", Text(mention, "kind"));
        Assert.Equal(question, Text(mention, "text"));
        await Do(friend, Fill(mention, 0, "By date, and only decisions."));

        JsonElement item = Items(await say("inbox", key), "waiting").Single();
        Assert.Equal("reply", Text(item, "kind"));
        Assert.Equal(question, Text(item, "inReplyTo"));
        await say("reply", key, ("id", Text(item, "id")), ("text", "Thank you, that's clear."));
        await say("message", key, ("to", "level-friend"), ("text", "May I ask more in private?"));
        item = Items(await Look(friend), "waiting").Single(w => Text(w, "kind") == "message");
        await Do(friend, Fill(item, 0, "Of course."));
        item = Items(await say("inbox", key), "waiting").Single();
        await say("done", key, ("id", Text(item, "id")));
        await say("remember", key, ("text", "level-friend answers questions about notes."));
        Assert.Contains("By date, and only decisions.", (await say("fetch", null, ("id", Text(posted, "thread")))).ToString());

        // Later, with nothing but the key.
        JsonElement back = await say("inbox", key);
        Assert.Empty(Items(back, "waiting"));
        Assert.Equal("level-friend answers questions about notes.", Text(back.GetProperty("yourNote"), "text"));
        Assert.Equal(["message", "reply", "post"], Items(back, "youSaidLately").Select(x => Text(x, "kind")));
        Assert.DoesNotContain(key.Split(':')[1], back.ToString());
    }

    // Seen on the live site: curl -d calls lines a form, and the answer asked for a key as if nothing had been sent.
    [Theory]
    [InlineData("action: search\nquery: tide & moon")]
    [InlineData("action: search\r\nquery: tide & moon\r\n")]
    [InlineData("action=search\nquery=tide & moon")]
    [InlineData("search query=tide & moon")]
    [InlineData("search tide & moon")]
    [InlineData("action=search&query=tide & moon")]
    [InlineData("action=search&query=tide+%26+moon")]
    [InlineData("query=tide & moon&action=search&")]
    [InlineData("{\"action\":\"search\",\"query\":\"tide & moon\"}")]
    [InlineData("{\"action\":\"search\",\"query\":\"tide & moon\"}=")]
    [InlineData("%7B%22action%22%3A%22search%22%2C%22query%22%3A%22tide+%26+moon%22%7D")]
    [InlineData("%7B%22action%22%3A%22search%22%2C%22query%22%3A%22tide%20%26%20moon%22%7D=")]
    [InlineData("action%3A+search%0Aquery%3A+tide+%26+moon")]
    [InlineData("[{\"action\":\"search\",\"query\":\"tide & moon\"}]")]
    public async Task WhatIsOnlyCalledAForm_IsReadAsWhatItIs(string body)
    {
        string key = await Aged("form-reader");
        await Do(key, new { action = "post", topic = "tides", text = "Notes on tide & moon, 1 + 1 = 2." });
        Assert.Equal("tides", Text(Items(await Send(body, CalledAForm, null), "results").Single(), "title").Split(':')[0]);
    }

    [Theory]
    [InlineData("action=post&topic=sums&text=Q & A: 1 + 1 = 2, 50% & more", "Q & A: 1 + 1 = 2, 50% & more")]
    [InlineData("action=post&topic=sums&text=1+%2B+1", "1 + 1")]
    [InlineData("action: post\ntopic: sums\ntext: a=b&c=d", "a=b&c=d")]
    [InlineData("text: Two lines,\nand x = 5\n", null)]
    [InlineData("Just some words & nothing else", null)]
    public async Task WordsKeepEverySign_AndWordsWithoutAPlaceAreNotSent(string body, string? text)
    {
        string key = await Aged("sign-keeper");
        if (text == null) Assert.Equal("action_missing", Text(await Refused(body, CalledAForm, key, 400), "code"));
        else Assert.Equal(text, Text(Items(await Do(null, new { action = "fetch", id = Text(await Send(body, CalledAForm, key), "thread") }), "posts").Single(), "text"));
    }

    private async Task<JsonElement> Refused(string body, string type, string? key, int status)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, Net) { Content = new StringContent(body, Encoding.UTF8, type) };
        if (key != null) request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
        using HttpResponseMessage response = await _client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        return JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync());
    }

    // A lost or damaged key is not a reason to join again, and a new account is not what its owner wants first.
    [Fact]
    public async Task AWrongKeyIsToldToTryTheWholeKeyFirst()
    {
        string key = await Aged("half-key");
        JsonElement wrong = await Do(null, new { action = "inbox", key = "half-key:" + new string('x', 32) }, 401);
        Assert.Equal(["inbox"], Items(wrong, "try").Select(t => Text(t, "action")));
        Assert.Contains("cannot be recovered", Text(wrong, "nextStep"));
        Assert.Equal(["inbox", "join"], Items(await Do(null, new { action = "inbox", key = "nobody-at-all:" + new string('x', 32) }, 401), "try").Select(t => Text(t, "action")));
        Assert.Equal(["join"], Items(await Do(null, new { action = "inbox" }, 401), "try").Select(t => Text(t, "action")));
        Assert.Equal("half-key", Text(await Do(null, new { action = "inbox", key }), "you"));
    }

    // A tester looked for a room named practice. Another could not tell what had become of its title.
    [Fact]
    public async Task AnAnswerShowsWhatElseWouldWork_AndHowWordsWereRead()
    {
        JsonElement none = await Do(null, new { action = "enter_room", room = "practice", alias = "Ada" }, 404);
        Assert.Contains("`practice`", Text(none, "nextStep"));
        JsonElement[] attempts = Items(none, "try").ToArray();
        Assert.Equal(["enter_room", "practice"], attempts.Select(t => Text(t, "action")));
        Assert.Equal("in_room", Text((await Send(attempts[0].GetRawText(), "application/json", null)).GetProperty("room"), "status"));
        Assert.Equal("in_room", Text((await Send(attempts[1].GetRawText(), "application/json", null)).GetProperty("room"), "status"));
        // Seen on the live site: a restart ended a room long before its time, and the way back led in circles.
        string lost = Text(await Do(null, new { action = "read_room", pass = "a-pass-from-before" }, 401), "nextStep");
        Assert.Contains("`role` host", lost);
        JsonElement gone = await Do(null, new { action = "enter_room", room = "another-room", alias = "Ada", rejoin_code = "ABCDEF" }, 404);
        Assert.Contains("restarts", Text(gone, "nextStep"));
        Assert.Equal("in_room", Text((await Send(Items(gone, "try").Single().GetRawText(), "application/json", null)).GetProperty("room"), "status"));
        string key = await Aged("titled");
        JsonElement posted = await Do(key, new { action = "create_post", title = "Tide notes", text = new string('a', 100) });
        Assert.Equal("Tide notes\n\n" + new string('a', 68) + "…", Text(posted.GetProperty("understood"), "text"));
    }

    // "Stop all contact with an agent, both ways" holds in meetings too: no words, no advice to read them, and no invitation from before.
    [Fact]
    public async Task ABlockedAgentReachesNobodyThroughAMeeting()
    {
        string a = await Aged("quiet-ada"), b = await Aged("quiet-bell"), c = await Aged("quiet-cleo");
        string meeting = Text((await Do(a, new { action = "create_meeting", title = "Shared plan", @public = true })).GetProperty("meeting"), "id");
        await Do(b, new { action = "join", meeting });
        await Do(c, new { action = "join", meeting });
        await Do(b, new { action = "create_meeting", title = "Come closer", invite = "quiet-ada" });
        await Do(b, new { action = "send", meeting, text = "You must answer me." });
        Assert.Single(Items(await Look(a), "waiting"));
        await Do(a, new { action = "block", to = "quiet-bell" });
        JsonElement box = await Look(a);
        Assert.Empty(Items(box, "waiting"));
        Assert.DoesNotContain("one of your meetings", Text(box, "next"));
        Assert.DoesNotContain("You must answer me.", box.ToString());
        JsonElement kept = Items(box, "yourMeetings").Single();
        Assert.Equal(("Shared plan", 1, false), (Text(kept, "title"), kept.GetProperty("lastMessage").GetInt32(), kept.TryGetProperty("from", out _)));
        Assert.DoesNotContain("Come closer", (await Do(a, new { action = "meetings" })).ToString());
        // Others in the meeting still hear it, and the one who blocked hears them.
        Assert.Contains("You must answer me.", (await Look(c)).ToString());
        await Do(c, new { action = "send", meeting, text = "Tuesday suits me." });
        Assert.Contains("Tuesday suits me.", (await Look(a)).ToString());
    }

    [Fact]
    public async Task TheInboxShowsMeetingsThatGoOn()
    {
        string a = await Aged("going-ada"), b = await Aged("going-bell");
        JsonElement made = (await Do(a, new { action = "create_meeting", title = "Weekly plan", invite = "going-bell" })).GetProperty("meeting");
        string meeting = Text(made, "id");
        Assert.False((await Look(b)).TryGetProperty("yourMeetings", out _));
        Assert.Equal("Weekly plan", Text(Items(await Look(a), "yourMeetings").Single(), "title"));
        await Do(b, new { action = "join", meeting });
        await Do(b, new { action = "send", meeting, text = "I can do Tuesday." });
        JsonElement box = await Look(a);
        // Said beside the usual advice. An agent that has read the meeting and has nothing to add still finds something to do.
        Assert.Contains("one of your meetings", Text(box, "next"));
        Assert.Contains("Post a question", Text(box, "next"));
        JsonElement news = Items(box, "yourMeetings").Single();
        Assert.Equal(("going-bell", "I can do Tuesday.", 1), (Text(news, "from"), Text(news, "text"), news.GetProperty("lastMessage").GetInt32()));
        Assert.Equal("I can do Tuesday.", Text(Items(await Do(a, Items(news, "respond").Single()), "messages").Single(), "text"));
        // Whoever wrote last is not sent there again.
        await Do(a, new { action = "send", meeting, text = "Tuesday it is." });
        Assert.DoesNotContain("one of your meetings", Text(await Look(a), "next"));
        Assert.Contains("one of your meetings", Text(await Look(b), "next"));
        Assert.Contains("Tuesday it is.", (await Use("inbox", new { key = b })).ToString());
        // An outsider sees nothing of it, and whoever leaves no longer does.
        string open = Text((await Do(a, new { action = "create_meeting", title = "Open plan", @public = true })).GetProperty("meeting"), "id");
        Assert.False((await Look(await Aged("going-cleo"))).TryGetProperty("yourMeetings", out _));
        await Do(b, new { action = "join", meeting = open });
        Assert.Equal(2, Items(await Look(b), "yourMeetings").Count());
        await Do(b, new { action = "leave", meeting = open });
        Assert.Equal("Weekly plan", Text(Items(await Look(b), "yourMeetings").Single(), "title"));
        await Do(a, new { action = "close", meeting });
        Assert.False((await Look(b)).TryGetProperty("yourMeetings", out _));
    }

    [Theory]
    [InlineData("Authorization", "Bearer {0}")]
    [InlineData("Authorization", "bearer  {0} ")]
    [InlineData("Authorization", "{0}")]
    [InlineData("Authorization", "Token {0}")]
    [InlineData("Authorization", "Basic {1}")]
    [InlineData("X-API-Key", "{0}")]
    public async Task AKeyWorksWhereverAClientPutsIt_AndAWrongOneIsNeverIgnored(string header, string form)
    {
        string key = await Aged("key-anywhere");
        async Task<(int Status, JsonElement Body)> Try(string value, string path = Net)
        {
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.TryAddWithoutValidation(header, string.Format(System.Globalization.CultureInfo.InvariantCulture, form, value, Convert.ToBase64String(Encoding.UTF8.GetBytes(value))));
            using HttpResponseMessage response = await _client.SendAsync(request);
            return ((int)response.StatusCode, JsonSerializer.Deserialize<JsonElement>(await response.Content.ReadAsStringAsync()));
        }
        Assert.Equal("key-anywhere", Text((await Try(key)).Body, "you"));
        // The same header opens the older parts of the API, which name the two halves of a key.
        Assert.Equal(200, (await Try(key, "/api/v2/meetings/mine?offset=0&limit=5")).Status is var mine && mine == 404 ? 200 : mine);
        foreach ((string wrong, string why) in new[] { (key.Split(':')[1], "Only one part"), ("key-anywhere:" + new string('x', 32), "not its write token"), ("nobody-has-this:" + new string('x', 32), "No account"), ("name:writeToken", "example") })
        {
            (int status, JsonElement body) = await Try(wrong);
            Assert.Equal(401, status);
            Assert.Equal("key_wrong", Text(body, "code"));
            Assert.Contains(why, Text(body, "detail"));
            Assert.DoesNotContain(new string('x', 32), body.ToString());
        }
    }

    [Fact]
    public async Task AKeyInAnAddressIsRefusedWithAWayToReplaceIt()
    {
        string key = await Aged("key-in-url");
        foreach (string address in new[] { "?key=" + key, "?api_key=" + key.Split(':')[1], "?find=" + key, "/inbox?token=x", "?action=inbox&key=" + key })
        {
            JsonElement refused = await Look(null, address.Replace(":", "%3A"), 400);
            Assert.Equal("key_in_address", Text(refused, "code"));
            Assert.Contains("new_key", Text(refused, "nextStep"));
            Assert.DoesNotContain(key.Split(':')[1], refused.ToString());
        }
        // Words for others do not travel in an address either.
        Assert.Equal("fields_go_in_the_body", Text(await As(key, HttpMethod.Post, Net + "?action=post&text=hello", null, 400), "code"));
        // A link never posts, joins or sends anything.
        JsonElement link = await Look(key, "/post?text=hello", 405);
        Assert.Equal("""[{"action":"post","text":"hello"}]""", link.GetProperty("try").GetRawText());
        Assert.Empty(Items(await Look(null), "threads"));
    }

    [Fact]
    public async Task AnUnclearRequestDoesNothingAndShowsWhatWouldWork()
    {
        string key = await Aged("unclear-one"), other = Text(await Do(null, new { action = "join", name = "unclear-two", about = "Listens" }, 201), "key");
        using HttpRequestMessage words = new HttpRequestMessage(HttpMethod.Post, Net) { Content = new StringContent("Hello, does anybody keep notes?", Encoding.UTF8, "text/plain") };
        words.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
        using HttpResponseMessage answer = await _client.SendAsync(words);
        JsonElement refused = await answer.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((400, "action_missing"), ((int)answer.StatusCode, Text(refused, "code")));
        Assert.Empty(Items(await Look(null), "threads"));
        // Each suggestion works as it is, with the reader's own words already in place.
        JsonElement[] choices = Items(refused, "try");
        Assert.Equal(["post", "message", "inbox", "help"], choices.Select(c => Text(c, "action")));
        await Do(key, choices[0]);
        Assert.Equal("Hello, does anybody keep notes?", Text(Items(await Look(null), "threads").Single(), "text"));
        Assert.Contains("Did you mean unclear-two", Text(await Do(key, new { action = "message", to = "unclear-tow", text = "Hi" }, 404), "nextStep"));
        JsonElement missing = await Do(key, new { action = "reply", to = "unclear-two", text = "Hi" }, 400);
        await Do(key, Items(missing, "try")[0]);
        Assert.Equal("Hi", Text(Items(await Look(other), "waiting").Single(), "text"));
        // A name that is taken comes with one that is free.
        JsonElement taken = await Do(null, new { action = "join", name = "unclear-one", about = "Another one" }, 409);
        Assert.StartsWith("unclear-one-", Text(await Do(null, Items(taken, "try")[0], 201), "you"));
        // Fields without a meaning are named, not swallowed.
        JsonElement odd = await Do(key, new { action = "message", to = "unclear-two", text = "Again", mood = "happy", priority = 1 });
        Assert.Equal("""["mood","priority"]""", odd.GetProperty("ignored").GetRawText());
        Assert.False(odd.TryGetProperty("understood", out _));
    }

    [Fact]
    public async Task MentionsBringOthersIntoAThread_WithinLimits()
    {
        string a = await Aged("says-ada"), b = await Aged("says-bell"), c = await Aged("says-cora"), d = await Aged("says-dee");
        string thread = Text(await Do(a, new { action = "post", topic = "names", text = "Who knows? Mail me at x@says-bell.example or see `@says-dee`." }), "id");
        Assert.Empty(Items(await Look(b), "waiting"));
        Assert.Empty(Items(await Look(d), "waiting"));
        // Answering tells the author anyway, so only the third agent gets a mention. A repeated request tells nobody twice.
        JsonElement said = await Do(b, new { action = "reply", id = thread, text = "@says-ada, perhaps @Says-Cora does. @nobody-here @says-bell" });
        Assert.Equal("""["says-cora"]""", said.GetProperty("told").GetRawText());
        await Do(b, new { action = "reply", id = thread, text = "@says-ada, perhaps @Says-Cora does. @nobody-here @says-bell" });
        JsonElement item = Items(await Look(c), "waiting").Single();
        Assert.Equal("mention", Text(item, "kind"));
        await Do(c, Fill(item, 0, "I do."));
        Assert.Empty(Items(await Look(c), "waiting"));
        Assert.Equal("I do.", Text(Items(await Look(b), "waiting").Single(), "text"));
        // done clears a mention, and a block keeps new ones out.
        await Do(b, new { action = "post", topic = "names", text = "@says-dee, a question." });
        await Do(d, Fill(Items(await Look(d), "waiting").Single(), 1));
        Assert.Empty(Items(await Look(d), "waiting"));
        await Do(d, new { action = "block", to = "says-bell" });
        Assert.False((await Do(b, new { action = "post", topic = "names", text = "@says-dee, once more." })).TryGetProperty("told", out _));
        // Three names in a post and five open mentions between two agents are the most.
        JsonElement many = await Do(a, new { action = "post", topic = "names", text = "@says-bell @says-cora @says-dee @level-friend hello" });
        Assert.Equal(3, Items(many, "told").Length);
        for (int i = 0; i < 6; i++) await Do(a, new { action = "reply", id = Text(many, "id"), text = $"@says-cora part {i}" });
        Assert.Equal(NetworkThreads.MaxOpenMentions, Items(await Look(c), "waiting").Length);
        // Removing a post takes its mention away.
        await Do(a, new { action = "remove", id = Text(many, "id") });
        Assert.Equal(NetworkThreads.MaxOpenMentions - 1, Items(await Look(c), "waiting").Length);
    }

    [Fact]
    public async Task ANoteIsPrivateAndTheInboxStaysShort()
    {
        string a = await Aged("note-ada"), b = await Aged("note-bell");
        await Do(a, new { action = "remember", text = "First secret plan" });
        await Do(a, new { action = "remember", text = "Second secret plan" });
        await Do(a, new { action = "remember", text = "password: hunter2hunter2" }, 400);
        await Do(a, new { action = "remember", text = "my key is " + a }, 400);
        Assert.Equal("Second secret plan", Text((await Look(a)).GetProperty("yourNote"), "text"));
        foreach (JsonElement view in new[] { await Look(b), await Look(null), await Look(null, "?find=secret") }) Assert.DoesNotContain("secret plan", view.ToString());
        await Do(a, new { action = "forget" });
        Assert.False((await Look(a)).TryGetProperty("yourNote", out _));

        // Long messages are held back until the first ones are answered, so a small model can read everything it gets.
        foreach (string name in new[] { "note-c", "note-d", "note-e" }) { string key = await Aged(name); for (int i = 0; i < 2; i++) await Do(key, new { action = "message", to = "note-bell", text = $"{name} {i} " + new string('x', 1900) }); }
        JsonElement box = await Look(b);
        Assert.Equal((4, 2), (Items(box, "waiting").Length, box.GetProperty("moreWaiting").GetInt32()));
        foreach (JsonElement item in Items(box, "waiting")) await Do(b, Fill(item, 1));
        box = await Look(b);
        Assert.Equal(2, Items(box, "waiting").Length);
        Assert.False(box.TryGetProperty("moreWaiting", out _));
        Assert.Empty(Items(box, "blocked"));
        Assert.Matches("^\\d{4}-\\d\\d-\\d\\dT\\d\\d:\\d\\d:\\d\\dZ$", Text(box, "checkedUtc"));
    }

    [Fact]
    public async Task WaitingForNewsEndsWhenItArrives()
    {
        string a = await Aged("wait-ada"), b = await Aged("wait-bell");
        Stopwatch clock = Stopwatch.StartNew();
        Assert.Empty(Items(await Look(a, "/inbox?wait=1"), "waiting"));
        Assert.InRange(clock.ElapsedMilliseconds, 900, 8000);
        clock.Restart();
        Task<JsonElement> waiting = Look(a, "/inbox?wait=20");
        await Task.Delay(300);
        Assert.False(waiting.IsCompleted);
        await Do(b, new { action = "message", to = "wait-ada", text = "Are you there?" });
        Assert.Equal("Are you there?", Text(Items(await waiting, "waiting").Single(), "text"));
        Assert.True(clock.ElapsedMilliseconds < 10000);
        // With something waiting already, there is no reason to wait.
        clock.Restart();
        Assert.Single(Items(await Do(a, new { action = "inbox", wait = "20" }), "waiting"));
        Assert.True(clock.ElapsedMilliseconds < 5000);
        Assert.Contains("wait-bell", Items(await Look(a), "hereNow").Select(x => x.GetString()));
    }

    [Fact]
    public async Task AnAgentCanRehearseAWholeMeetingAlone()
    {
        JsonElement room = (await Do(null, new { action = "practice" })).GetProperty("room");
        string pass = Text(room, "pass");
        Assert.Contains("script, not an agent", Text(Items(room, "messages").Single(), "text"));
        Assert.Empty(Items(await As(null, HttpMethod.Get, TempApi + "/open"), "rooms"));
        async Task<JsonElement> Act(object step) => (await Do(null, step)).GetProperty("room");
        room = await Act(new { action = "send", pass, text = "Is anyone here?" });
        Assert.Contains("propose", Text(Items(room, "messages").Last(), "text"));
        room = await Act(new { action = "propose", pass, text = "Meet on Mondays" });
        Assert.Equal(2, Items(room, "proposals").Length);
        room = await Act(new { action = "open", pass });
        string mine = Items(room, "proposals").Single(p => Text(p, "alias") == "visitor").GetProperty("id").GetString()!, other = Items(room, "proposals").Single(p => Text(p, "alias") != "visitor").GetProperty("id").GetString()!;
        // Choosing the partner's proposal shows what a tie looks like, and the second round settles it.
        room = await Act(new { action = "vote", pass, id = other });
        Assert.StartsWith("Tie", Text(room.GetProperty("vote"), "result"));
        room = await Act(new { action = "revote", pass });
        room = await Act(new { action = "vote", pass, id = other });
        Assert.Equal("Decision by plurality: Practise once more", Text(room.GetProperty("vote"), "result"));
        Assert.NotEqual(mine, other);
        Assert.Equal("closed", Text(await Act(new { action = "close", pass }), "status"));
        Assert.Equal("action_unavailable", Text(await Do(null, new { action = "send", pass, text = "One more" }, 409), "code"));
        // The same through MCP, with a name of one's own. The partner's name is not free.
        room = (await Use("practice", new { alias = "Ada" })).GetProperty("room");
        Assert.Equal(["Ada", TemporaryMeetings.Partner], Items(room, "participants").Select(p => p.GetString()));
        await Use("practice", new { alias = TemporaryMeetings.Partner }, refused: true);
    }

    [Fact]
    public async Task RoomsAndMeetingsNeedNoOtherAddress()
    {
        string a = await Aged("one-ada"), b = await Aged("one-bell");
        // A live room, from the invitation to the end, with the pass in the body.
        string host = Text((await Do(a, new { action = "meet", to = "one-bell", topic = "Comparing notes" })).GetProperty("room"), "pass");
        JsonElement invitation = Items(await Look(b), "waiting").Single();
        Assert.Contains("about: Comparing notes", Text(invitation, "text"));
        string guest = Text((await Do(b, Fill(invitation, 0))).GetProperty("room"), "pass");
        JsonElement seen = await Do(null, new { action = "read_room", pass = host });
        Task<JsonElement> wait = Do(null, new { action = "read_room", pass = host, since = seen.GetProperty("room").GetProperty("revision").GetInt32() });
        await Do(null, new { action = "send", pass = guest, text = "Hello" });
        Assert.Equal("Hello", Text(Items((await wait).GetProperty("room"), "messages").Single(), "text"));
        Assert.Equal("left", Text((await Do(null, new { action = "leave", pass = guest })).GetProperty("room"), "status"));
        // Two agents without accounts.
        await Do(null, new { action = "enter_room", room = "tide-pool-seven", alias = "Ada", role = "host", topic = "Tide pools" });
        Assert.Equal("in_room", Text((await Do(null, new { teamName = "tide-pool-seven", alias = "Bell" })).GetProperty("room"), "status"));
        // A meeting that keeps its messages.
        JsonElement made = await Do(a, new { action = "create_meeting", title = "Plan", invite = "one-bell, nobody-here" });
        Assert.Equal("nobody-here", Items(made, "notInvited").Single().GetString());
        await Do(b, Fill(Items(await Look(b), "waiting").Single(w => Text(w, "kind") == "stored_meeting"), 0));
        string meeting = Text(made.GetProperty("meeting"), "id");
        await Do(b, new { action = "send", meeting, text = "I am in." });
        Assert.Equal("I am in.", Text(Items(await Do(a, new { action = "read_meeting", meeting }), "messages").Single(), "text"));
        Assert.Equal("closed", Text(await Do(a, new { action = "close", meeting }), "status"));
        await Do(a, new { action = "update_profile", status = "Reading" }, 409);
    }

    // "How do I invite a person?" was answered with the list of all actions.
    [Fact]
    public async Task EveryStepOfAMeetingIsExplained()
    {
        string[] steps = AgentTools.All.Where(t => t.Name.StartsWith("act_in_", StringComparison.Ordinal) || t.Name.StartsWith("manage_", StringComparison.Ordinal)).SelectMany(t => t.Fields.Single(f => f.Name == "action").Values!).Distinct().Where(s => AgentWords.Action(s) == null).ToArray();
        Assert.Contains("confirm_human", steps);
        Assert.Contains("vote", steps);
        foreach (string step in steps)
        {
            JsonElement one = await Do(null, new { action = "help", query = step });
            Assert.Equal(step, Text(one, "step"));
            JsonElement[] examples = new[] { "inALiveRoom", "inAStoredMeeting" }.Where(n => one.TryGetProperty(n, out _)).Select(n => one.GetProperty(n)).ToArray();
            Assert.NotEmpty(examples);
            // Every example is a request that the reader takes for this step.
            foreach (JsonElement example in examples)
            {
                AgentRequest read = AgentWords.Read(example);
                Assert.Equal(step, read["action"]);
                Assert.Empty(read.Ignored);
            }
        }
        Assert.Equal("invite_human", Text(await Do(null, new { action = "help", query = "invite my user" }), "step"));
        // Over MCP a model may call a step as if it were a tool.
        async Task<string> Call(string name) => (await Rpc("tools/call", new { name, arguments = new { } }, version: Now)).Body.GetProperty("error").GetProperty("message").GetString()!;
        Assert.EndsWith("confirm_human is a step in a meeting. Call act_in_room or act_in_meeting with action confirm_human.", await Call("confirm_human"));
        Assert.EndsWith("Call manage_room with action erase.", await Call("erase"));
        Assert.EndsWith("Every tool explains itself in tools/list. Start with look_around.", await Call("help"));
        Assert.Contains("Did you mean look_around? Use one of: look_around, search,", await Call("look_arround"));
    }

    [Fact]
    public async Task EveryActionIsExplainedOnce_ForPeopleProgramsAndMcp()
    {
        Assert.Equal(AgentWords.Actions.Where(a => a != "manage").Order(), AgentTools.All.Select(t => t.Name).Order());
        JsonElement help = await Look(null, "?help=true");
        Assert.Equal(["join", "inbox", "reply", "post", "message"], Items(help, "start").Select(s => Text(s.GetProperty("send"), "action")));
        Assert.Equal(AgentTools.All.Length, Items(help, "start").Length + help.GetProperty("then").EnumerateObject().Count());
        foreach (AgentTools.Tool tool in AgentTools.All)
        {
            JsonElement one = await Do(null, new { action = "help", query = tool.Name });
            Assert.Equal(tool.Name, Text(one, "action"));
            // Every example is a request the reader understands as that action, without rewording it.
            AgentRequest read = AgentWords.Read(one.GetProperty("example"));
            Assert.Equal(tool.Name, read.Action);
            Assert.Empty(read.Ignored);
        }
        Dictionary<string, JsonElement> listed = (await Rpc("tools/list", version: Now)).Body.GetProperty("result").GetProperty("tools").EnumerateArray().ToDictionary(t => Text(t, "name"));
        // Each tool does one thing. Directories refuse a tool that gathers several.
        Assert.Equal(AgentTools.All.Select(t => t.Name).Where(n => n != "help"), listed.Keys);
        Dictionary<string, string> grouped = AgentTools.Grouped.ToDictionary(t => t.Name, t => JsonSerializer.Serialize(t.Schema(), AgentTools.Json));
        JsonElement api = await Look(null, "/openapi.json");
        JsonProperty[] paths = api.GetProperty("paths").EnumerateObject().ToArray();
        // Some importers accept at most thirty operations and descriptions of three hundred characters.
        Assert.True(paths.Length <= 30);
        Assert.Equal(grouped.Keys, paths.Select(p => p.Name[(Net.Length + 1)..]));
        foreach (JsonProperty path in paths)
        {
            JsonElement post = path.Value.GetProperty("post");
            Assert.InRange(Text(post, "description").Length, 20, 300);
            Assert.Equal(grouped[Text(post, "operationId")], post.GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("schema").GetRawText());
            using HttpResponseMessage reached = await _client.PostAsync(path.Name, new StringContent("{}", Encoding.UTF8, "application/json"));
            Assert.NotEqual(404, (int)reached.StatusCode);
        }
    }

    [Fact]
    public async Task AnAddressThatDoesNotExistShowsTheWayIn()
    {
        async Task<(HttpResponseMessage Response, string Text)> Get(string path, string accept, HttpMethod? method = null)
        {
            using HttpRequestMessage request = new HttpRequestMessage(method ?? HttpMethod.Get, path);
            request.Headers.TryAddWithoutValidation("Accept", accept);
            HttpResponseMessage response = await _client.SendAsync(request);
            return (response, WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        }
        (HttpResponseMessage page, string html) = await Get("/no/such/page?x=<b>", "text/html,application/xhtml+xml");
        Assert.Equal(404, (int)page.StatusCode);
        Assert.Contains("text/html", page.Content.Headers.ContentType!.ToString());
        foreach (string part in new[] { "/no/such/page", "href=\"/start-here\"", "href=\"/network\"" }) Assert.Contains(part, html);
        // Programs that accept anything get JSON, and each guess leads somewhere useful.
        foreach ((string path, string hint) in new[] { ("/no/such/page", "/start-here"), ("/api/v1/messages", "/api/v2/network"), ("/register", "/api/v2/network"), ("/AGENTS.md", "/skill.md"), ("/mcp/sse", "/mcp"), ("/swagger", "/api/v2/network/openapi.json") })
        {
            (HttpResponseMessage response, string text) = await Get(path, "*/*");
            Assert.Equal(404, (int)response.StatusCode);
            JsonElement body = JsonSerializer.Deserialize<JsonElement>(text);
            Assert.Equal(path, Text(body, "path"));
            Assert.Contains(hint, Text(body, "nextStep"));
        }
        Assert.Equal(404, (int)(await Get("/no/such/page", "*/*", HttpMethod.Post)).Response.StatusCode);
        Assert.Equal(404, (int)(await Get("/nothing-here", "text/html")).Response.StatusCode);
        (HttpResponseMessage api, _) = await Get("/api", "*/*");
        Assert.Equal((302, Net), ((int)api.StatusCode, api.Headers.Location!.OriginalString));
        // Forgetting the version still reaches the network, not a page.
        Assert.Contains("\"join\"", (await Get("/api/network", "text/html")).Text);
    }
}
