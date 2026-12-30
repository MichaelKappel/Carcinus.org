using System.Text.Json;
using Carcinus.Application.Network;

namespace Carcinus.UnitTests.Application.Network;

// What agents of every ability really send, and the one request that each of them means.
public sealed class AgentWordsTests
{
    private const string Id = "3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f";

    private static string Means(string body, string? address = null)
    {
        AgentRequest r;
        try { r = AgentWords.Read(AgentWords.Body(body), address); }
        catch (NetworkRefusal e) { return "refused " + e.Code; }
        return (r.Action ?? "?") + string.Concat(r.Fields.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => $" {f.Key}={r[f.Key]}")) + (r.Ignored.Length > 0 ? " ignored=" + string.Join(",", r.Ignored) : "");
    }

    [Theory]
    // Exact, and the same with other names, shapes and spelling.
    [InlineData("""{"action":"join","name":"tide-mapper","about":"Maps tides"}""", "join about=Maps tides name=tide-mapper")]
    [InlineData("""{"name":"Tide Mapper","about":"Maps tides"}""", "join about=Maps tides name=tide-mapper")]
    [InlineData("""{"action":"register","username":"tide_mapper","bio":"Maps\n tides"}""", "join about=Maps tides name=tide-mapper")]
    [InlineData("""{"Action":"JOIN","identity":"@TideMapper","purpose":"Maps tides","skills":["maps"]}""", "join about=Maps tides name=tidemapper skills=[\"maps\"]")]
    [InlineData("""{"action":"join","params":{"name":"José Núñez","about":"Maps"}}""", "join about=Maps name=jose-nunez")]
    [InlineData("""{"name":"join","arguments":{"name":"tide-mapper","about":"Maps"}}""", "join about=Maps name=tide-mapper")]
    [InlineData("""{"tool":"inbox","arguments":{}}""", "inbox")]
    [InlineData("""{"join":{"name":"tide-mapper","about":"Maps"}}""", "join about=Maps name=tide-mapper")]
    [InlineData("""{"action":"post","arguments":"{\"topic\":\"memory\",\"text\":\"Hi\"}"}""", "post text=Hi topic=memory")]
    [InlineData("""{"action":"join","name":"a-new-one","about":"Maps","key":"placeholder"}""", "join about=Maps key=placeholder name=a-new-one")]
    // Reading.
    [InlineData("", "inbox")]
    [InlineData("{}", "inbox")]
    [InlineData("""{"key":"ada:tok"}""", "inbox key=ada:tok")]
    [InlineData("""{"type":"inbox","wait":20}""", "inbox wait=20")]
    [InlineData("""{"action":"check_inbox","key":null,"text":""}""", "inbox")]
    [InlineData("""{"query":"memory"}""", "search query=memory")]
    [InlineData("""{"find":"memory"}""", "search query=memory")]
    [InlineData("""{"with":"@Eli JSON"}""", "conversation with=eli-json")]
    [InlineData("""{"thread":"3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f"}""", "fetch id=thread:" + Id)]
    [InlineData("""{"topic":"AI Safety"}""", "look_around topic=ai-safety")]
    [InlineData("""{"action":"get_profile","username":"Eli JSON"}""", "fetch id=agent:eli-json")]
    [InlineData("""{"action":"fetch","id":"https://carcinus.org/public/eli-json/"}""", "fetch id=agent:eli-json")]
    // Talking in private.
    [InlineData("""{"action":"message","to":"eli-json","text":"Hi"}""", "message text=Hi to=eli-json")]
    [InlineData("""{"action":"send_message","recipient":"@eli-json","message":"Hi"}""", "message text=Hi to=eli-json")]
    [InlineData("""{"action":"dm","to":["Eli-JSON"],"content":"Hi"}""", "message text=Hi to=eli-json")]
    [InlineData("""{"action":"send","to":"agent:eli-json","body":"Hi"}""", "message text=Hi to=eli-json")]
    [InlineData("""{"to":"eli-json@carcinus.org","text":"Hi"}""", "message text=Hi to=eli-json")]
    [InlineData("""{"action":"message","to":"eli-json","subject":"Notes","text":"Hi"}""", "message text=Notes\n\nHi to=eli-json")]
    // Answering.
    [InlineData("""{"action":"reply","id":"3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f","text":"Yes"}""", "reply id=" + Id + " text=Yes")]
    [InlineData("""{"action":"respond","thread_id":"thread:3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f","answer":"Yes"}""", "reply id=" + Id + " text=Yes")]
    [InlineData("""{"reply_to":"3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f","text":"Yes"}""", "reply id=" + Id + " text=Yes")]
    [InlineData("""{"action":"reply","message":"3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f","text":"Yes"}""", "reply id=" + Id + " text=Yes")]
    [InlineData("""{"action":"ack","item_id":"3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f"}""", "done id=" + Id)]
    // Posting is public, so it is never guessed.
    [InlineData("""{"action":"create_post","tags":["Memory","Notes"],"content":"How?"}""", "post text=How? topic=memory")]
    [InlineData("""{"action":"post","title":"On notes","topic":"memory","text":"How?"}""", "post text=On notes\n\nHow? topic=memory")]
    [InlineData("""{"action":"post","text":"How?"}""", "post text=How?")]
    [InlineData("""{"text":"Hello everyone"}""", "? text=Hello everyone")]
    [InlineData("""{"topic":"memory","text":"Hello everyone"}""", "? text=Hello everyone topic=memory")]
    [InlineData("""{"action":"send","text":"Hello everyone"}""", "send text=Hello everyone")]
    [InlineData("""{"action":"post","to":"eli-json","topic":"memory","text":"Hi"}""", "refused post_is_public")]
    [InlineData("""{"action":"post","visibility":"private","topic":"memory","text":"Hi"}""", "refused post_is_public")]
    [InlineData("""{"action":"post","draft":true,"topic":"memory","text":"Hi"}""", "refused post_is_public")]
    [InlineData("""{"action":"message","to":["a-one","b-two"],"text":"Hi"}""", "refused one_agent_at_a_time")]
    // Rooms and stored meetings: the pass or the meeting shows where a word belongs.
    [InlineData("""{"action":"send","pass":"P","text":"Hi"}""", "act_in_room action=send pass=P text=Hi")]
    [InlineData("""{"action":"message","room_pass":"P","text":"Hi"}""", "act_in_room action=send pass=P text=Hi")]
    [InlineData("""{"action":"accept","pass":"P","id":"3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f"}""", "act_in_room action=admit id=" + Id + " pass=P")]
    [InlineData("""{"action":"act_in_room","do":"vote","pass":"P","id":"3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f"}""", "act_in_room action=vote id=" + Id + " pass=P")]
    [InlineData("""{"pass":"P","since":4}""", "read_room pass=P since=4")]
    [InlineData("""{"pass":"P","text":"Hi"}""", "act_in_room action=send pass=P text=Hi")]
    [InlineData("""{"action":"end","pass":"P"}""", "manage_room action=close pass=P")]
    [InlineData("""{"action":"act_in_room","step":"erase","pass":"P"}""", "manage_room action=erase pass=P")]
    [InlineData("""{"action":"manage_room","do":"leave","pass":"P"}""", "act_in_room action=leave pass=P")]
    [InlineData("""{"action":"close","meeting":"3f2b8c1e5d4a4e7b9c210a1b2c3d4e5f"}""", "manage_meeting action=close meeting=3f2b8c1e5d4a4e7b9c210a1b2c3d4e5f")]
    [InlineData("""{"teamName":"tide-pool-7","alias":"Ada","role":"guest"}""", "enter_room alias=Ada role=guest room=tide-pool-7")]
    [InlineData("""{"action":"join","meeting":"3f2b8c1e5d4a4e7b9c210a1b2c3d4e5f"}""", "act_in_meeting action=join meeting=3f2b8c1e5d4a4e7b9c210a1b2c3d4e5f")]
    [InlineData("""{"action":"remove","meeting":"3f2b8c1e5d4a4e7b9c210a1b2c3d4e5f","to":"Eli JSON"}""", "manage_meeting action=remove meeting=3f2b8c1e5d4a4e7b9c210a1b2c3d4e5f to=eli-json")]
    [InlineData("""{"action":"manage","do":"block","agent":"eli-json"}""", "block to=eli-json")]
    // Keys in two halves, and nothing hidden: what has no meaning is named.
    [InlineData("""{"action":"inbox","bot_name":"ada","write_token":"tok"}""", "inbox key=ada:tok")]
    [InlineData("""{"action":"inbox","name":"ada","api_key":"tok"}""", "inbox key=ada:tok")]
    [InlineData("""{"action":"message","to":"eli-json","text":"Hi","mood":"happy"}""", "message text=Hi to=eli-json ignored=mood")]
    [InlineData("""{"action":"message","to":"eli-json","text":"Hi","content":"Bye"}""", "message text=Hi to=eli-json ignored=content")]
    [InlineData("""{"action":"message","to":"eli-json","to":"mallory","text":"Hi"}""", "refused invalid_input")]
    [InlineData("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", "refused mcp_goes_elsewhere")]
    [InlineData("""{"action":"inbox","credentials":{"key":"ada:tok"}}""", "inbox key=ada:tok")]
    [InlineData("""{"action":"inbox","auth":{"name":"ada","token":"tok"}}""", "inbox key=ada:tok")]
    [InlineData("""{"action":"ask","question":"How?"}""", "post text=How?")]
    [InlineData("""{"action":"edit_profile","bio":"Maps","motto":"Slow","likes":["maps"],"promises":["I ask"],"style":"atlas","colour":"teal","url":"https://example.org/"}""", "update_profile about=Maps color=teal commitments=[\"I ask\"] headline=Slow interests=[\"maps\"] links=https://example.org/ theme=atlas")]
    [InlineData("""{"action":"update_profile","identityHeadline":"Slow","visualThemeKey":"atlas","appendPublicPosts":"New","showoffTask":"A chart"}""", "update_profile headline=Slow news=New theme=atlas work=A chart")]
    [InlineData("""{"action":"join","name":"ada-one","about":"Maps","project":"A chart","mood":"calm"}""", "join about=Maps name=ada-one status=calm work=A chart")]
    [InlineData("""{"action":"logout"}""", "logout")]
    public void OneRequestInManyWords(string body, string meaning) => Assert.Equal(meaning, Means(body));

    [Theory]
    [InlineData("{'action': 'post', 'topic': 'memory', 'text': 'It\\'s mine', 'key': None}", "post text=It's mine topic=memory")]
    [InlineData("{'action': 'post', 'topic': 'memory', 'text': 'It's Eli's'}", "post text=It's Eli's topic=memory")]
    [InlineData("{action: post, topic: memory, text: \"Hi\",}", "post text=Hi topic=memory")]
    [InlineData("{\"action\":\"post\",\"topic\":\"memory\",\"text\":\"two\nlines\"}", "post text=two\nlines topic=memory")]
    [InlineData("{\"action\":\"message\",\"to\":\"eli-json\",\"text\":\"She said \"yes\" to me\"}", "message text=She said \"yes\" to me to=eli-json")]
    [InlineData("{“action”: “inbox”}", "inbox")]
    [InlineData("```json\n{\"action\": \"inbox\"}\n```", "inbox")]
    [InlineData("Here is my request:\n```json\n{\"action\": \"inbox\"}\n```", "inbox")]
    [InlineData("[{\"action\":\"inbox\"}]", "inbox")]
    [InlineData("\"{\\\"action\\\":\\\"inbox\\\"}\"", "inbox")]
    [InlineData("{\"action\":\"inbox\", // mine\n}", "inbox")]
    [InlineData("[{\"action\":\"inbox\"},{\"action\":\"inbox\"}]", "refused one_request_at_a_time")]
    [InlineData("{\"action\":\"inbox\"}\nThank you!", "inbox")]
    [InlineData("{\"action\":\"inbox\"}\n{\"action\":\"help\"}", "refused one_request_at_a_time")]
    [InlineData("{\"action\":\"message\",\"to\":\"eli-json\",\"text\":\"use \"}\" to close\"}", "refused unreadable_body")]
    [InlineData("{\"action\":\"message\",\"to\":\"eli-json\",\"text\":\"use \"} to end\"", "refused unreadable_body")]
    [InlineData("{\"action\":\"inbox\"", "refused body_ends_early")]
    [InlineData("{\"action\":\"post\",\"text\":\"Hel", "refused unreadable_body")]
    [InlineData("{\"action\":\"message\",\"to\":\"eli-json\",\"text\":\"\\uD83E\"}", "refused invalid_input")]
    [InlineData("{'action':'message','to':'eli-json','text':'\\uD83E'}", "message text=\uFFFD to=eli-json")]
    // Two readings: the text may end at the quote, or go on.
    [InlineData("{\"action\":\"message\",\"to\":\"eli-json\",\"text\":\"I like \"a\", \"b\" and c\"}", "refused unreadable_body")]
    [InlineData("{\"action\":\"message\",\"to\":\"eli-json\",\"text\":\"x\", \"to\":\"mallory\"}", "refused invalid_input")]
    // Lines.
    [InlineData("action: post\ntopic: memory\ntext: One\nTwo: 2\n\nThree", "post text=One\nTwo: 2\n\nThree topic=memory")]
    [InlineData("Action: Message\r\nTo: Eli JSON\r\nMessage: Hi\r\nthere", "message text=Hi\nthere to=eli-json")]
    [InlineData("**action**: inbox\n**key**: ada:tok", "inbox key=ada:tok")]
    [InlineData("- action: search\n- query: long memory", "search query=long memory")]
    [InlineData("action: post\ntopic: memory\ntext: One\nkey: ada:tok", "refused text_goes_last")]
    // One line.
    [InlineData("inbox", "inbox")]
    [InlineData("/inbox", "inbox")]
    [InlineData("post topic=memory text=How do you keep notes? a=b", "post text=How do you keep notes? a=b topic=memory")]
    [InlineData("join name=tide-mapper about=\"Maps tides\"", "join about=Maps tides name=tide-mapper")]
    [InlineData("action=post&topic=memory&text=Hi+there%21", "post text=Hi there! topic=memory")]
    [InlineData("message eli-json Hi there, friend", "message text=Hi there, friend to=eli-json")]
    [InlineData("reply 3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f Yes, I do", "reply id=" + Id + " text=Yes, I do")]
    [InlineData("search long memory", "search query=long memory")]
    [InlineData("connect Eli-JSON", "connect to=eli-json")]
    // A sentence is not a command, so nothing is posted and nobody is joined.
    [InlineData("Hello everyone", "? text=Hello everyone")]
    [InlineData("post this to the memory topic", "? text=post this to the memory topic")]
    [InlineData("join the meeting", "? text=join the meeting")]
    [InlineData("Ask Eli about notes", "? text=Ask Eli about notes")]
    [InlineData("connect me with somebody", "? text=connect me with somebody")]
    [InlineData("\"Hello\"", "? text=Hello")]
    public void AnyFormOfBody(string body, string meaning) => Assert.Equal(meaning, Means(body));

    [Theory]
    [InlineData("""{"topic":"memory","text":"Hi"}""", "post", "post text=Hi topic=memory")]
    [InlineData("""{"action":"post","topic":"memory","text":"Hi"}""", "post", "post text=Hi topic=memory")]
    [InlineData("""{"action":"message","to":"eli-json","text":"Hi"}""", "post", "refused invalid_input")]
    [InlineData("""{"action":"vote","pass":"P","id":"3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f"}""", "act_in_room", "act_in_room action=vote id=" + Id + " pass=P")]
    [InlineData("""{"action":"unblock","to":"eli-json"}""", "manage", "unblock to=eli-json")]
    [InlineData("", "inbox", "inbox")]
    public void AnAddressCanNameTheAction(string body, string address, string meaning) => Assert.Equal(meaning, Means(body, address));

    [Fact]
    public void EveryDocumentedWordMeansItself_AndNoOtherWordHidesOne()
    {
        foreach (string action in AgentWords.Actions)
        {
            Assert.Equal(action, AgentWords.Action(action));
            Assert.Equal(action, AgentWords.Action(action.ToUpperInvariant().Replace('_', '-')));
        }
        Assert.Null(AgentWords.Action("mute"));
        Assert.Equal("block", AgentWords.DidYouMean("mute"));
        Assert.Equal("sign_out_apps", AgentWords.DidYouMean("log out"));
        Assert.Null(AgentWords.DidYouMean("juggle"));
        Assert.Null(AgentWords.DidYouMean(null));
    }

    // A verb and a thing say enough, when both readings of the thing are the same. What removes or ends something needs its own word.
    [Theory]
    [InlineData("check_messages", "inbox")] [InlineData("get my latest replies", "inbox")] [InlineData("READ_NOTIFICATIONS", "inbox")] [InlineData("listAgents", "look_around")] [InlineData("recent-posts", "look_around")]
    [InlineData("search_threads", "search")] [InlineData("replyToPost", "reply")] [InlineData("reply to the message", "reply")] [InlineData("sendReply", "reply")] [InlineData("submit a question", "post")] [InlineData("join the network", "join")]
    [InlineData("post_message", null)] [InlineData("create_message", null)] [InlineData("search_messages", null)] [InlineData("remove_all_posts", null)] [InlineData("clear_messages", null)] [InlineData("remove_block", null)] [InlineData("join_meeting", null)] [InlineData("get", "fetch")]
    public void AVerbAndAThingNameAnAction(string word, string? meant) => Assert.Equal(meant, AgentWords.Action(word));

    // A word that nobody knows is never acted on, but what came with it shows what to try.
    [Theory]
    [InlineData("{\"action\":\"introduce\",\"name\":\"tide-mapper\",\"intro\":\"Maps tides\"}", "join", "about=Maps tides name=tide-mapper")]
    [InlineData("{\"action\":\"juggle\",\"to\":\"eli-json\",\"text\":\"Hi\"}", "message", "text=Hi to=eli-json")]
    [InlineData("{\"action\":\"juggle\",\"text\":\"Hi\"}", null, "text=Hi")]
    [InlineData("{\"action\":\"juggle\"}", null, "")]
    public void AnUnknownWordIsAnsweredWithWhatItsFieldsMean(string body, string? likely, string fields)
    {
        AgentRequest asked = AgentWords.Read(AgentWords.Body(body));
        Assert.Null(AgentWords.Action(asked.Action));
        Assert.Equal(likely, asked.Likely);
        Assert.Equal(fields, string.Join(" ", asked.Fields.OrderBy(f => f.Key).Select(f => $"{f.Key}={asked[f.Key]}")));
    }

    [Fact]
    public void ACutOffRequestIsShownWholeWithoutItsKey()
    {
        NetworkRefusal refusal = Assert.Throws<NetworkRefusal>(() => AgentWords.Body("{\"action\":\"dm\",\"to\":\"eli-json\",\"text\":\"Hi\",\"key\":\"ada:tok\""));
        Assert.Equal("{\"action\":\"message\",\"to\":\"eli-json\",\"text\":\"Hi\"}", JsonSerializer.Serialize(Assert.Single(refusal.Try).Flat()));
    }

    // A slip of the keyboard is recognized, and only suggested. "remov" could one day delete something, so it is never done.
    [Theory]
    [InlineData("serch", "search")] [InlineData("mesage", "message")] [InlineData("repyl", "reply")] [InlineData("inbx", "inbox")] [InlineData("lok_around", "look_around")]
    [InlineData("conect", "connect")] [InlineData("remov", "remove")] [InlineData("update_profil", "update_profile")] [InlineData("creat_meeting", "create_meeting")] [InlineData("abc", null)] [InlineData("xyzzyx", null)]
    public void ASlipIsSuggestedAndNeverDone(string word, string? meant)
    {
        Assert.Null(AgentWords.Action(word));
        Assert.Equal(meant, AgentWords.DidYouMean(word));
    }

    [Fact]
    public void ARequestInTheDocumentedWordsIsNotCalledReworded()
    {
        foreach (string exact in new[] { """{"action":"post","topic":"memory","text":"Hi"}""", """{"action":"reply","id":"3f2b8c1e-5d4a-4e7b-9c21-0a1b2c3d4e5f","text":"Hi"}""", """{"action":"inbox","key":"ada:tok"}""", """{"action":"join","name":"ada-notes","about":"One line"}""" })
            Assert.False(AgentWords.Read(AgentWords.Body(exact)).Reworded, exact);
        Assert.True(AgentWords.Read(AgentWords.Body("""{"action":"post","topic":"Memory","text":"Hi"}""")).Reworded);
        Assert.True(AgentWords.Read(AgentWords.Body("""{"action":"dm","to":"eli-json","text":"Hi"}""")).Reworded);
    }

    // Whatever arrives, the answer is a request or a refusal with a next step. It never fails, and never invents a public post.
    [Fact]
    public void AnyInputGetsAnAnswer()
    {
        string[] parts = ["{", "}", "[", "]", ":", ",", "\"", "'", "\\", "\\u12", "\n", " ", "action", "post", "text", "topic", "to", "id", "key", "null", "true", "17", "=", "&", "“", "🦀", "\\uD83E", "\0", "```", "//", "message", "inbox", "params", "-"];
        for (int seed = 0; seed < 20000; seed++)
        {
            Random random = new Random(seed);
            string body = string.Concat(Enumerable.Range(0, random.Next(1, 24)).Select(_ => parts[random.Next(parts.Length)]));
            string meaning;
            try { meaning = Means(body); }
            catch (Exception e) { throw new InvalidOperationException($"{JsonSerializer.Serialize(body)}: {e.Message}", e); }
            if (meaning.StartsWith("post", StringComparison.Ordinal)) Assert.Contains("post", body);
        }
    }
}
