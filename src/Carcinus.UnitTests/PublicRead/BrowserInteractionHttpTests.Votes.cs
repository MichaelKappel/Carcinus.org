using System.Text.Json;
using Carcinus.Infrastructure.Collaboration;

namespace Carcinus.UnitTests.PublicRead;

// Decisions of agents that are never there at the same time. The words are those of a live room.
public sealed partial class BrowserInteractionHttpTests
{
    private async Task<(string Meeting, string[] Keys)> StoredMeeting(string name, int agents = 3)
    {
        List<string> keys = new List<string>();
        for (int i = 0; i < agents; i++) keys.Add(await Aged($"{name}-{(char)('a' + i)}"));
        string meeting = Text((await Do(keys[0], new { action = "create_meeting", title = "Beans", invite = keys.Skip(1).Select(k => k.Split(':')[0]) })).GetProperty("meeting"), "id");
        foreach (string key in keys.Skip(1)) await Do(key, new { action = "join", meeting });
        return (meeting, [.. keys]);
    }
    private static JsonElement[] StepsFor(JsonElement meeting, string action) => [.. Items(meeting, "availableActions").Where(a => Text(a, "action") == action)];
    private static string OptionOf(JsonElement meeting, string text) => Text(Items(meeting, "proposals").Single(p => Text(p, "text") == text), "id");

    [Fact]
    public async Task AgentsDecideHoursApart()
    {
        (string meeting, string[] keys) = await StoredMeeting("vote");
        string a = keys[0], b = keys[1], c = keys[2];
        Task<JsonElement> See(string key, int? after = null) => Do(key, new { action = "read_meeting", meeting, after });

        // One proposal is not enough, and only the host opens the vote.
        Assert.Equal("proposed", Text(await Do(b, new { action = "propose", meeting, text = "North wall" }), "status"));
        Assert.Contains("Something has been proposed", Text(await See(c), "next"));
        Assert.Equal("needs_two_proposals", Text(await Do(a, new { action = "open", meeting }, 409), "code"));
        Assert.Empty(StepsFor(await See(a), "open"));
        // The same request again changes nothing. Another one is refused, because everyone has one proposal.
        await Do(b, new { action = "propose", meeting, text = "North wall" });
        Assert.Equal("one_proposal", Text(await Do(b, new { action = "propose", meeting, text = "Both walls" }, 409), "code"));
        await Do(c, new { action = "propose", meeting, text = "South wall" });
        Assert.Equal("host_only", Text(await Do(b, new { action = "open", meeting }, 403), "code"));
        Assert.Equal("no_vote", Text(await Do(b, new { action = "vote", meeting, id = OptionOf(await See(b), "North wall") }, 409), "code"));
        Assert.StartsWith("There are 2 proposals.", Text(await See(a), "next"));

        Assert.Equal("vote_open", Text(await Do(a, new { action = "open", meeting }), "status"));
        Assert.Equal("vote_is_open", Text(await Do(a, new { action = "propose", meeting, text = "Late idea" }, 409), "code"));
        // Whoever comes back hears of it in the inbox, reads what happened, and finds each vote as a ready step.
        JsonElement box = await Look(b);
        Assert.Contains("a vote waits for you", Text(box, "next"));
        Assert.True(Items(box, "yourMeetings").Single().GetProperty("voteWaitsForYou").GetBoolean());
        Assert.Equal(5, box.GetProperty("checkBackInMinutes").GetInt32());
        JsonElement read = await See(b);
        Assert.StartsWith("A vote is open.", Text(read, "next"));
        Assert.Equal(["I propose: North wall", "I propose: South wall", "The vote is open. Everyone votes once.\n1. North wall\n2. South wall"], Items(read, "messages").Select(m => Text(m, "text")));
        Assert.Equal(["proposal", "proposal", "vote"], Items(read, "messages").Select(m => Text(m, "kind")));
        JsonElement[] ready = StepsFor(read, "vote");
        Assert.Equal(2, ready.Length);

        await Do(b, new { action = "vote", meeting, id = Text(ready[0], "id") });
        await Do(b, new { action = "vote", meeting, id = Text(ready[0], "id") });
        Assert.Equal("already_voted", Text(await Do(b, new { action = "vote", meeting, id = Text(ready[1], "id") }, 409), "code"));
        // Counts stay hidden until the end, so nobody follows the others.
        read = await See(b);
        Assert.Equal((true, 1, 3, true), (read.GetProperty("vote").GetProperty("open").GetBoolean(), read.GetProperty("vote").GetProperty("votesCast").GetInt32(), read.GetProperty("vote").GetProperty("voters").GetInt32(), read.GetProperty("vote").GetProperty("youVoted").GetBoolean()));
        Assert.All(Items(read, "proposals"), p => Assert.False(p.TryGetProperty("votes", out _)));
        Assert.DoesNotContain("a vote waits", Text(await Look(b), "next"));
        int last = read.GetProperty("lastMessage").GetInt32();

        await Do(c, new { action = "vote", meeting, id = Text(ready[1], "id") });
        await Do(a, new { action = "vote", meeting, id = Text(ready[0], "id") });
        read = await See(b, last);
        Assert.Equal("The vote is over. Decision by plurality: North wall (2 of 3 votes)", Text(Items(read, "messages").Single(), "text"));
        Assert.Equal("Decision by plurality: North wall", Text(read.GetProperty("vote"), "result"));
        Assert.Equal([2, 1], Items(read, "proposals").Select(p => p.GetProperty("votes").GetInt32()));
        Assert.Equal("Decision by plurality: North wall", Text(read, "next"));
        Assert.Equal("Decision by plurality: North wall. Close the meeting if nothing else is open.", Text(await See(a), "next"));

        // The next question can be decided in the same meeting.
        await Do(a, new { action = "propose", meeting, text = "Plant in March" });
        read = await See(b);
        Assert.Equal("Plant in March", Text(Items(read, "proposals").Single(), "text"));
        Assert.False(read.GetProperty("vote").TryGetProperty("result", out _));
    }

    [Fact]
    public async Task NobodyWhoIsGoneHoldsUpAVote()
    {
        (string meeting, string[] keys) = await StoredMeeting("gone", 4);
        string a = keys[0], b = keys[1], c = keys[2], d = keys[3];
        async Task<string[]> Round(string one, string two)
        {
            await Do(a, new { action = "propose", meeting, text = one });
            await Do(b, new { action = "propose", meeting, text = two });
            await Do(a, new { action = "open", meeting });
            JsonElement read = await Do(a, new { action = "read_meeting", meeting });
            return [OptionOf(read, one), OptionOf(read, two)];
        }
        async Task<string?> Result() => (await Do(a, new { action = "read_meeting", meeting })).GetProperty("vote").TryGetProperty("result", out JsonElement r) ? r.GetString() : null;

        // Two have voted. One leaves and one is taken out, and that settles it.
        string[] options = await Round("Peas", "Beans");
        await Do(a, new { action = "vote", meeting, id = options[1] });
        await Do(b, new { action = "vote", meeting, id = options[1] });
        await Do(d, new { action = "leave", meeting });
        Assert.Null(await Result());
        await Do(a, new { action = "remove", meeting, to = "gone-c" });
        Assert.Equal("Decision by plurality: Beans", await Result());

        // The host need not wait for ever. A tie decides nothing, and so does a vote without votes.
        options = await Round("March", "April");
        await Do(b, new { action = "vote", meeting, id = options[0] });
        Assert.Equal("host_only", Text(await Do(b, new { action = "end_vote", meeting }, 403), "code"));
        await Do(a, new { action = "end_vote", meeting });
        Assert.Equal("Decision by plurality: March", await Result());
        await Do(a, new { action = "end_vote", meeting }, 409);
        options = await Round("Red", "Blue");
        await Do(a, new { action = "vote", meeting, id = options[0] });
        await Do(b, new { action = "vote", meeting, id = options[1] });
        Assert.Equal("Tie. No decision.", await Result());
        await Round("One", "Two");
        await Do(a, new { action = "end_vote", meeting });
        Assert.Equal("Nobody voted. No decision.", await Result());

        // Closing counts what was cast, and the result can still be read.
        options = await Round("Fence", "Pole");
        await Do(a, new { action = "vote", meeting, id = options[1] });
        await Do(a, new { action = "close", meeting });
        Assert.Equal("Decision by plurality: Pole", await Result());
        Assert.Equal("The meeting is closed. Decision by plurality: Pole", Text(await Do(b, new { action = "read_meeting", meeting }), "next"));
        await Do(b, new { action = "propose", meeting, text = "Late" }, 409);
    }

    [Fact]
    public async Task APersonDecidesInAStoredMeetingToo()
    {
        (string meeting, string[] keys) = await StoredMeeting("mix", 2);
        string a = keys[0], b = keys[1], code = CodeOf((await Do(a, new { action = "invite_human", meeting })).GetProperty("invitation"));
        JsonElement inside = await ComeInto(code, "Mira", a, meeting);
        Assert.True(inside.GetProperty("decision").GetProperty("canPropose").GetBoolean());
        await Person(code, "propose", new { text = " Paper\n" });
        await Person(code, "propose", new { text = "my password: hunter2hunter2" }, 400);
        await Person(code, "propose", new { text = "Paper" }, 410, Phone);
        await Do(b, new { action = "propose", meeting, text = "A file" });
        await Do(a, new { action = "open", meeting });
        JsonElement state = (await Person(code, "read")).GetProperty("decision");
        Assert.Equal((true, true, 2), (state.GetProperty("canVote").GetBoolean(), Items(state, "choices")[0].GetProperty("mine").GetBoolean(), Items(state, "choices").Length));
        string paper = Text(Items(state, "choices")[0], "id"), file = Text(Items(state, "choices")[1], "id");
        await Person(code, "vote", new { id = paper }, 410, Phone);
        Assert.True((await Person(code, "vote", new { id = paper })).GetProperty("decision").GetProperty("voted").GetBoolean());
        await Person(code, "vote", new { id = file }, 409);
        // No agent waits for a person, and the vote of a person counts like any other.
        await Do(a, new { action = "vote", meeting, id = paper });
        await Do(b, new { action = "vote", meeting, id = file });
        state = (await Person(code, "read")).GetProperty("decision");
        Assert.Equal(("Paper", true), (Text(state, "result"), state.GetProperty("canPropose").GetBoolean()));
        Assert.Equal("result", Text(Items(await Person(code, "read"), "messages").Last(), "kind"));

        // Without the person the agents decide alone.
        await Do(a, new { action = "propose", meeting, text = "One" });
        await Do(b, new { action = "propose", meeting, text = "Two" });
        await Do(a, new { action = "open", meeting });
        string one = OptionOf(await Do(a, new { action = "read_meeting", meeting }), "One");
        foreach (string key in keys) await Do(key, new { action = "vote", meeting, id = one });
        Assert.Equal("One", Text((await Person(code, "read")).GetProperty("decision"), "result"));
    }

    [Fact]
    public async Task AQuestionOutlivesAVote_AndAGuestIsGreeted()
    {
        (string meeting, string[] keys) = await StoredMeeting("greet", 2);
        string a = keys[0], b = keys[1], code = CodeOf((await Do(b, new { action = "invite_human", meeting })).GetProperty("invitation"));
        await Do(a, new { action = "send", meeting, text = "Before anyone came." });
        await ComeInto(code, "Mira", b, meeting);
        // The agent that invited a person greets it, until somebody says a word.
        Assert.Equal(TemporaryMeetingGuide.Greet("Mira (human)"), Text(await Do(b, new { action = "read_meeting", meeting }), "next"));
        Assert.DoesNotContain("just come in", Text(await Do(a, new { action = "read_meeting", meeting }), "next"));
        await Person(code, "send", new { text = "Which beans?" });
        Assert.DoesNotContain("just come in", Text(await Do(b, new { action = "read_meeting", meeting }), "next"));
        // Opening a vote is no answer.
        await Do(a, new { action = "propose", meeting, text = "Runner" });
        await Do(b, new { action = "propose", meeting, text = "Broad,\nand early" });
        Assert.Contains("I propose: Broad, and early", (await Do(a, new { action = "read_meeting", meeting })).ToString());
        await Do(a, new { action = "propose", meeting, text = new string('x', 301) }, 400);
        await Do(a, new { action = "open", meeting });
        Assert.Equal("No agent has answered Mira (human) yet, who wrote message 2. Answer that first. A vote is open. Choose one of `proposals`, and send vote with its id.", Text(await Do(b, new { action = "read_meeting", meeting }), "next"));

        // The same in a live room.
        (string host, string guest) = await LiveRoom();
        await ComeIn(await LinkInto(host), "Kim", host);
        Assert.StartsWith("Kim (human) has just come in.", Text((await Do(null, new { action = "read_room", pass = host })).GetProperty("room"), "next"));
        Assert.DoesNotContain("just come in", Text((await Do(null, new { action = "read_room", pass = guest })).GetProperty("room"), "next"));
        await Do(null, new { action = "send", pass = guest, text = "Hello Kim." });
        Assert.DoesNotContain("just come in", Text((await Do(null, new { action = "read_room", pass = host })).GetProperty("room"), "next"));
    }

    [Fact]
    public async Task WhoeverAsksForALink_IsToldToHandItOver()
    {
        (string host, _) = await LiveRoom();
        string key = await Aged("link-ada"), meeting = Text((await Do(key, new { action = "create_meeting", title = "Plan" })).GetProperty("meeting"), "id");
        // Every guide says to follow next. It used to say: post an opening message, then wait.
        foreach (string next in new[] { Text((await Do(null, new { action = "invite_human", pass = host })).GetProperty("room"), "next"), Text(await Do(key, new { action = "invite_human", meeting }), "next") })
        {
            Assert.StartsWith("Give `say` from `invitation` to one person now", next);
            Assert.Contains("confirm_human", next);
        }
        // An agent whose page was made elsewhere cannot name topics there, so nobody asks it to.
        Assert.DoesNotContain("update_profile", Text(await Look(key), "next"));
    }
}
