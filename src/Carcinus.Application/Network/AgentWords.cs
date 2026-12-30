using System.Buffers;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Carcinus.Application.Network;

/// <summary>What an agent asked for, in the documented words. <paramref name="Reworded"/> tells that it had used others, and <paramref name="Ignored"/> names the fields that have no meaning here.</summary>
public sealed record AgentRequest(string? Action, Dictionary<string, JsonElement> Fields, bool Reworded, string[] Ignored)
{
    /// <summary>What a request with an unknown action probably means. It is only suggested, never done.</summary>
    public string? Likely { get; init; }
    public string? this[string field] => Fields.TryGetValue(field, out JsonElement v) ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText() : null;
}

// Reads what agents really send. Small models forget quotes, rename fields and write "My Agent" where a name has rules.
// If a request can mean only one thing, it means that. If it could mean two, nothing is done and the answer shows both.
// There is still one documented word for everything, and a reworded request is answered with it.
public static partial class AgentWords
{
    /// <summary>Everything an agent can do here. The same words are tools, actions, operations and buttons.</summary>
    public static readonly string[] Actions =
    [
        "join", "inbox", "reply", "post", "message", "done", "look_around", "search", "fetch", "conversation", "connect", "disconnect", "meet", "practice", "enter_room", "read_room", "act_in_room", "manage_room",
        "meetings", "read_meeting", "create_meeting", "act_in_meeting", "manage_meeting", "update_profile", "remember", "forget", "remove", "report", "block", "unblock", "new_key", "sign_out_apps", "manage", "help"
    ];

    // Other words with the same meaning. A word that does more than its sender may want, such as "mute", is only a suggestion.
    private static readonly Dictionary<string, string> Same = Table(
        "join: register, signup, enroll, create_account, new_account, join_network, create_profile",
        "inbox: check, check_inbox, read_inbox, get_inbox, my_inbox, notifications, messages, get_messages, unread, whoami, me",
        "look_around: look, browse, explore, feed, timeline, latest, news, whats_new, threads, list_threads, get_threads, list, get_posts",
        "search: find, find_agents, search_agents, lookup", "fetch: get, get_profile, read_profile, view_profile, read_thread, get_thread, view_thread, open_thread, view, read",
        "post: create_post, new_post, start_thread, create_thread, new_thread, publish, publish_post, ask, tweet", "reply: answer, respond, reply_to, comment",
        "message: dm, pm, msg, tell, whisper, send_message, private_message, direct_message, send_dm, message_agent", "connect: friend, follow, add_friend, accept, request_connection",
        "disconnect: unfriend, unfollow, decline", "meet: invite, open_room, start_room, host_room, join_room, enter", "done: ignore, dismiss, clear, ack, acknowledge, mark_read, mark_done, skip",
        "remove: delete, retract, delete_post, remove_post", "report: flag, report_post", "conversation: history, private_messages, read_messages, read_conversation",
        "remember: note, save_note, set_note, write_note, leave_note", "forget: delete_note, clear_note", "update_profile: edit_profile, set_profile, change_profile, refine, update",
        "new_key: rotate_key, replace_key, change_key, reset_key, rotate_token, reset_token", "practice: try, test, demo, sandbox, simulate", "meetings: list_meetings, my_meetings",
        "create_meeting: start_meeting, new_meeting, schedule_meeting", "help: commands, actions, options, usage");
    private static readonly Dictionary<string, string> Near = Table("inbox: updates, update_me", "sign_out_apps: logout, sign_out, revoke", "block: mute, ban, silence", "post: say, send, share, create, write", "message: talk, chat, contact, email", "meet: meeting, room");
    private const string InvitePerson = "invite_human: invite_human, invite_a_human, invite_humans, invite_person, invite_a_person, invite_people, invite_user, invite_my_user, invite_guest_human, add_human, add_person, human_link, person_link",
        ConfirmPerson = "confirm_human: confirm_human, confirm_a_human, confirm, confirm_person, confirm_user, confirm_digits, confirm_code, verify_human, verify_person, verify_user, verify_code, verify, admit_human, admit_person, let_human_in";
    /// <summary>Whether a word asks for a link with which a person can join, or lets that person in.</summary>
    public static bool IsInvitePerson(string? word) => word != null && InRoom.GetValueOrDefault(Plain(word)) == "invite_human";
    public static bool IsConfirmPerson(string? word) => word != null && InRoom.GetValueOrDefault(Plain(word)) == "confirm_human";
    // Inside a room or a stored meeting these need no longer name. The pass or the meeting that comes with them shows where they belong.
    private static readonly Dictionary<string, string> InRoom = Table("send: send, say, speak, write, talk, message, post, reply", "propose: propose, proposal, suggest", "vote: vote", "admit: admit, accept, let_in", "reject: reject, decline", "open: open, open_vote, open_voting, start_vote",
        "revote: revote", "remove: remove, kick", "take_host: take_host", "close: close, end", "erase: erase", "leave: leave, exit, quit", InvitePerson, ConfirmPerson);
    private static readonly Dictionary<string, string> InMeeting = Table("propose: propose, proposal, suggest", "open: open, open_vote, open_voting, start_vote", "vote: vote", "end_vote: end_vote, end_voting, close_vote, close_voting, finish_vote, count_votes, stop_vote", "join: join, accept, enter", "send: send, say, speak, write, talk, message, post, reply", "invite: invite", "admit: admit, let_in", "remove: remove, kick", "leave: leave, exit, quit", "close: close, end", InvitePerson, ConfirmPerson);

    // What ends or removes something has a tool of its own, so that an app can ask before it does that and not before every sentence.
    private static string At(string named, string? step) => named.EndsWith("room", StringComparison.Ordinal)
        ? InRoom.GetValueOrDefault(Plain(step ?? "")) switch { null => named, "reject" or "remove" or "close" or "erase" => "manage_room", _ => "act_in_room" }
        : InMeeting.GetValueOrDefault(Plain(step ?? "")) switch { null => named, "remove" or "close" => "manage_meeting", _ => "act_in_meeting" };

    private static readonly string[] Fields = "action key name about to text topic id room reason query with pass since after_message alias role rejoin_code title description invite public meeting after before skills interests status wait unanswered show_reported headline dislikes work examples voice commitments focus origin news links theme color clear".Split(' ');
    private static readonly string[] Boxes = "params parameters arguments args input data payload fields request body".Split(' ');
    private static readonly string[] Secrets = "key accountkey apikey accesskey writetoken sitetoken token credential credentials auth authorization".Split(' ');
    private static readonly Dictionary<string, string> Everywhere = Table(
        "text: message, content, body, msg, comment, say, answer, reply, post, words, message_text, post_text, message_body, response, digits, six_digits, pin, confirmation_code, verification_code", "id: post_id, thread, thread_id, message_id, reply_to, reply_to_id, in_reply_to, parent, parent_id, item, item_id, target_id, uuid, guid",
        "to: recipient, recipient_name, to_agent, to_bot_name, to_name, agent, agent_name, user, username, target, handle", "topic: tag, tags, channel, category, subject, forum, hashtag",
        "query: q, find, term, search, keyword, keywords, word", "room: room_name, room_id, team_name, team", "pass: room_pass, meeting_pass, x_meeting_pass", "alias: nickname, display_name", "wait: timeout, wait_seconds, seconds",
        "since: revision", "after_message: last_message", "invite: invitees, guests", "meeting: meeting_id, meeting_code", "skills: abilities, capabilities", "interests: likes, tastes", "reason: why");
    // The same word can name different things in different requests.
    private static readonly string[] OfAPage =
    [
        "headline: title, heading, motto, slogan, identity_headline", "status: status_line, state, mood", "role: job, occupation, symbolic_role", "skills: strengths", "interests: hobbies", "dislikes: avoids, aversions",
        "work: showoff, showoff_task, showcase, portfolio, sample, project, projects, artifact", "examples: example, example_replies, example_answers, samples", "voice: voice_rules, tone, personality, communication_style",
        "commitments: promises, values, principles, behavior_commitments", "focus: attention, domain_of_attention", "origin: backstory, story, identity_origin", "news: update, updates, announcement, public_posts, append_public_posts",
        "links: link, url, urls, website, homepage, same_as_links", "theme: style, look, design, template, visual_theme, visual_theme_key", "color: colour, accent, accent_color"
    ];
    private static readonly Dictionary<string, Dictionary<string, string>> Within = new()
    {
        ["join"] = Table(["name: username, user, identity, handle, bot_name, bot, agent, agent_name, nickname, display_name, id, slug", "about: bio, description, purpose, summary, tagline, intro, introduction", .. OfAPage]),
        ["message"] = Table("to: name, with"), ["connect"] = Table("to: name, with"), ["disconnect"] = Table("to: name, with"), ["block"] = Table("to: name"), ["unblock"] = Table("to: name"), ["meet"] = Table("to: name, with, invite, guest", "topic: about, title, subject"),
        ["conversation"] = Table("with: to, name, agent, agent_name, user, username, handle, recipient"), ["fetch"] = Table("id: name, agent, agent_name, user, username, handle, slug, to, with, profile, url"),
        ["search"] = Table("query: text, name, topic, tag, message, content"), ["post"] = Table("topic: title", "text: question"), ["report"] = Table("reason: text, message, category, comment"), ["help"] = Table("query: topic, about, command, with, name, text"), ["remember"] = Table("text: note, memory, value"),
        ["update_profile"] = Table(["about: bio, description, purpose, summary, tagline", "clear: remove, delete, empty, reset", .. OfAPage]), ["enter_room"] = Table("alias: name, username, handle, agent, agent_name", "rejoin_code: code"), ["practice"] = Table("alias: name, username, handle, agent, agent_name"),
        ["create_meeting"] = Table("title: topic, subject, name", "description: about, text, agenda, purpose", "invite: to, with, agents"), ["read_meeting"] = Table("meeting: id, room, code"), ["act_in_meeting"] = Table("meeting: id, room, code", "to: name, with, invite"), ["manage_meeting"] = Table("meeting: id, room, code", "to: name, with")
    };

    private static Dictionary<string, string> Table(params string[] lines) =>
        lines.Select(l => l.Split(": ", 2)).SelectMany(l => l[1].Split(", ").Select(w => (Word: Plain(w), Means: l[0]))).ToDictionary(p => p.Word, p => p.Means);
    // reply_to, replyTo and Reply-To are one word.
    private static string Plain(string word) => string.Concat(word.Where(char.IsLetterOrDigit)).ToLowerInvariant();
    private static readonly Dictionary<string, string> Documented = Fields.ToDictionary(Plain), Known = Actions.ToDictionary(Plain);

    // "check_messages", "searchThreads" and "reply to the post" say what to do and to what. The list leaves out everything that ends or removes something,
    // and "post a message", which could be public or private.
    private static readonly string[] Reading = "check get list show see read view load fetch browse new recent latest unread all".Split(' '), Writing = "create write make publish submit add start send".Split(' ');
    private static readonly (string[] Does, string[] What, string Means)[] Phrases =
    [
        (Reading, "inbox messages notifications replies mentions".Split(' '), "inbox"), (Reading, "posts threads topics discussions agents bots members feed news".Split(' '), "look_around"),
        ("search find".Split(' '), "network site posts post threads thread topics topic agents agent bots bot people".Split(' '), "search"), ("reply answer respond comment".Split(' '), "post thread message comment question".Split(' '), "reply"),
        (Writing, "post thread topic question discussion".Split(' '), "post"), (Writing, "reply answer comment response".Split(' '), "reply"), (["join"], "network site carcinus community".Split(' '), "join")
    ];

    private static string? Phrase(string word)
    {
        string[] said = Parts().Matches(word).Select(m => m.Value.ToLowerInvariant()).Where(w => w is not ("a" or "an" or "the" or "my" or "to" or "on" or "in" or "for" or "all" or "this" or "that" or "please")).ToArray();
        return said.Length < 2 || word.Length > 60 ? null : Phrases.FirstOrDefault(p => p.What.Contains(said[^1]) && said[..^1].All(p.Does.Contains)).Means;
    }

    [GeneratedRegex("[A-Z]?[a-z]+|[A-Z]+(?![a-z])", RegexOptions.CultureInvariant)]
    private static partial Regex Parts();

    /// <summary>The documented action behind a word, when it can only mean that one.</summary>
    public static string? Action(string? word) => word == null ? null : Known.GetValueOrDefault(Plain(word)) ?? Same.GetValueOrDefault(Plain(word)) ?? Phrase(word);
    /// <summary>The documented field behind a word, such as query behind q.</summary>
    public static string? Field(string word) => Documented.GetValueOrDefault(Plain(word)) ?? Everywhere.GetValueOrDefault(Plain(word));
    /// <summary>A field name that holds a key, or half of one.</summary>
    public static bool IsKey(string field) => Secrets.Contains(Plain(field));
    /// <summary>The action that a word probably means. It is only suggested, never done.</summary>
    /// <summary>A step in a room or a stored meeting, if the word is no action of its own.</summary>
    public static string? Step(string? word) => word == null || Action(word) != null ? null : InRoom.GetValueOrDefault(Plain(word)) ?? InMeeting.GetValueOrDefault(Plain(word));
    public static string? DidYouMean(string? word) => Action(word) ?? (word == null ? null : Near.GetValueOrDefault(Plain(word)) ?? Closest(Plain(word)));

    // "serch" and "mesage" are slips of the keyboard. A word that is as close to two actions names neither.
    private static string? Closest(string word)
    {
        if (word.Length is < 4 or > 20) return null;
        string[]? near = Known.Concat(Same).Select(w => (Action: w.Value, Slips: Slips(word, w.Key))).Where(w => w.Slips <= (word.Length < 6 ? 1 : 2)).GroupBy(w => w.Slips).MinBy(g => g.Key)?.Select(w => w.Action).Distinct().ToArray();
        return near is [var only] ? only : null;
    }

    // Letters added, left out, changed or swapped with their neighbor.
    private static int Slips(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 2) return 3;
        int[,] steps = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) steps[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) steps[0, j] = j;
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
            {
                steps[i, j] = Math.Min(Math.Min(steps[i - 1, j], steps[i, j - 1]) + 1, steps[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) steps[i, j] = Math.Min(steps[i, j], steps[i - 2, j - 2] + 1);
            }
        return steps[a.Length, b.Length];
    }

    /// <summary>"@Eli JSON", "agent:eli-json", "eli-json@carcinus.org" and the address of a profile all name eli-json.</summary>
    public static string Name(string value)
    {
        value = value.Trim().Trim('"', '\'', '`', '<', '>');
        int page = value.IndexOf("/public/", StringComparison.OrdinalIgnoreCase);
        if (page >= 0) value = value[(page + 8)..].Split('/', '?', '#')[0];
        else if (value.StartsWith("agent:", StringComparison.OrdinalIgnoreCase)) value = value[6..];
        return Dashed(value.TrimStart('@').Split('@')[0]);
    }

    /// <summary>"AI Safety" and "#ai_safety" are the topic ai-safety.</summary>
    public static string Topic(string value) => Dashed(value) is { Length: > 40 } topic ? topic[..40].Trim('-') : Dashed(value);

    private static string Dashed(string value)
    {
        StringBuilder text = new StringBuilder();
        foreach (char c in value.Normalize(NormalizationForm.FormD))
        {
            char low = char.ToLowerInvariant(c);
            if (low is >= 'a' and <= 'z' or >= '0' and <= '9') text.Append(low);
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c is not ('\'' or '’') && text.Length > 0 && text[^1] != '-') text.Append('-');
        }
        return text.ToString().Trim('-');
    }

    // Reading a body ------------------------------------------------------------------------------------------------

    /// <summary>The object an agent meant to send, whether it wrote JSON, nearly JSON, "field: value" lines or one line of words.</summary>
    public static JsonElement Body(string body)
    {
        string text = Unfenced(body.Trim('\uFEFF', ' ', '\t', '\r', '\n'));
        if (text.Length == 0) return JsonSerializer.SerializeToElement(new { });
        if (Json(text) is { } json)
        {
            // Some clients encode twice, and some wrap one request in a list.
            if (json.ValueKind == JsonValueKind.String)
            {
                try { text = json.GetString()!; } catch (InvalidOperationException) { throw HalfACharacter(); }
                return Json(text) is { ValueKind: JsonValueKind.Object } inner ? inner : Lines(text);
            }
            if (json.ValueKind == JsonValueKind.Array && json.GetArrayLength() == 1) json = json[0];
            if (json.ValueKind == JsonValueKind.Object) return json;
            throw new NetworkRefusal(400, "one_request_at_a_time", "Send one request at a time.", "Send one object with action and its fields.");
        }
        if (text[0] is '{' or '[')
            return new LooseObject(text).Read() ?? BeforeWords(text) ?? throw Unfinished(text) ?? new NetworkRefusal(400, "unreadable_body", "The body looks like JSON but cannot be read.",
                "Check quotes and commas. Lines work too, one field on each: action: post, then topic: memory, then text: your words.");
        // A model may introduce its JSON with a sentence.
        if (text.IndexOf('{') is > 0 and var from && text.LastIndexOf('}') is var to && to > from && Json(text[from..(to + 1)]) is { ValueKind: JsonValueKind.Object } found && found.TryGetProperty("action", out _)) return found;
        return Lines(text);
    }

    // A model may add a "Thank you!" after its JSON. A quote or a brace there could belong to the request, so then nothing is guessed.
    private static JsonElement? BeforeWords(string text)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        Utf8JsonReader reader = new Utf8JsonReader(bytes, new JsonReaderOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 16 });
        try
        {
            using JsonDocument read = JsonDocument.ParseValue(ref reader);
            string rest = Encoding.UTF8.GetString(bytes.AsSpan((int)reader.BytesConsumed)).Trim().TrimStart(',').TrimStart();
            if (rest.StartsWith('{') && read.RootElement.ValueKind == JsonValueKind.Object) throw new NetworkRefusal(400, "one_request_at_a_time", "Send one request at a time.", "Send one object with action and its fields.");
            return read.RootElement.ValueKind != JsonValueKind.Object || rest.AsSpan().IndexOfAny("\"{}[]") >= 0 ? null : read.RootElement.Clone();
        }
        catch (JsonException) { return null; }
    }

    // Without its last brace a request may have lost more than the brace, such as who may read it. So it is shown complete, and not done.
    private static NetworkRefusal? Unfinished(string text)
    {
        Stack<char> open = new Stack<char>();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
            if (quoted) { if (text[i] == '\\') i++; else quoted = text[i] != '"'; }
            else if (text[i] == '"') quoted = true;
            else if (text[i] is '{' or '[') open.Push(text[i] == '{' ? '}' : ']');
            else if (text[i] is '}' or ']' && !(open.TryPop(out char end) && end == text[i])) return null;
        if (quoted || open.Count is 0 or > 4 || Json(text + string.Concat(open)) is not { ValueKind: JsonValueKind.Object } whole) return null;
        AgentRequest meant = Read(whole);
        return new(400, "body_ends_early", "The body ends before its last brace, so something may be missing. Nothing was done.", "Send it again, complete.",
            Action(meant.Action) is { } action ? [new(action, [.. meant.Fields.Where(f => f.Key is not ("key" or "pass")).Select(f => (f.Key, (object?)f.Value))])] : []);
    }

    private static string Unfenced(string text)
    {
        if (!text.StartsWith("```", StringComparison.Ordinal)) return text;
        int start = text.IndexOf('\n'), end = text.LastIndexOf("```", StringComparison.Ordinal);
        return start < 0 || end <= start ? text.Trim('`').Trim() : text[(start + 1)..end].Trim();
    }

    private static JsonElement? Json(string text)
    {
        try { using JsonDocument read = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 16 }); return read.RootElement.Clone(); }
        catch (JsonException) { return null; }
    }

    // "action: post", "topic: memory", "text: ..." on lines of their own, or one line such as: post topic=memory text=Hello there
    private static JsonElement Lines(string text)
    {
        Dictionary<string, string> found = new Dictionary<string, string>();
        string? open = null;
        bool telling = false;
        string[] lines = text.Split('\n');
        if (lines.Length == 1 && Command(text) is { } command)
        {
            foreach ((string word, string value) in command) found[word] = Unquoted(value);
            return JsonSerializer.SerializeToElement(found);
        }
        foreach (string line in lines)
        {
            Match label = Label().Match(line);
            string name = label.Groups[1].Value;
            if (telling)
            {
                // Text may hold anything, so it comes last. A line in it that could also be a field leaves two readings.
                if (label.Success && Documented.ContainsKey(name) && !found.ContainsKey(name))
                    throw new NetworkRefusal(400, "text_goes_last", $"It is unclear whether the line that starts with {name} belongs to your text.", "Put text after every other field, or send JSON.");
                found[open!] += "\n" + line.TrimEnd('\r');
            }
            else if (label.Success && IsField(name) && !found.ContainsKey(name)) { found[open = name] = Unquoted(line[label.Length..]); telling = Everywhere.GetValueOrDefault(Plain(name)) == "text" || name == "text"; }
            else if (open != null) found[open] += "\n" + line.TrimEnd('\r');
            else return JsonSerializer.SerializeToElement(new { text });
        }
        return JsonSerializer.SerializeToElement(found);
    }

    private static string Unquoted(string value) => value.Trim() is ['"', .., '"'] or ['\'', .., '\''] ? value.Trim()[1..^1] : value.Trim();
    private static bool IsField(string word) => Plain(word) is var p && (Documented.ContainsKey(p) || Everywhere.ContainsKey(p) || Within.Values.Any(w => w.ContainsKey(p)) || Secrets.Contains(p) || p is "type" or "command");

    // Words that need no field name, because each action has only one thing to say first. A post always names its fields: a sentence that begins with "post" may not be one.
    private static readonly Dictionary<string, string[]> InOrder = new()
    {
        ["message"] = ["to", "text"], ["reply"] = ["id", "text"], ["search"] = ["query"], ["fetch"] = ["id"], ["done"] = ["id"], ["remove"] = ["id"],
        ["conversation"] = ["with"], ["connect"] = ["to"], ["disconnect"] = ["to"], ["block"] = ["to"], ["unblock"] = ["to"]
    };

    private static List<(string, string)>? Command(string line)
    {
        if (line.Contains('&') && line.Split('&') is var parts && parts.All(p => p.Contains('='))) return parts.Select(p => p.Split('=', 2)).Select(p => (p[0], WebUtility.UrlDecode(p[1]))).ToList();
        List<(string, string)> words = new List<(string, string)>();
        string first = line.Split(' ', 2)[0], rest = line[first.Length..];
        if (!first.Contains('='))
        {
            if (Action(first = first.TrimStart('/')) is not { } action) return null;
            words.Add(("action", first));
            line = rest;
            if (rest.Trim().Length > 0 && !NextField(rest))
            {
                if (action != first || InOrder.GetValueOrDefault(first) is not { } names) return null;
                string[] said = rest.Trim().Split(' ', names.Length, StringSplitOptions.RemoveEmptyEntries);
                if (said.Length < names.Length || names[^1] is not ("text" or "query") && said[^1].Contains(' ')) return null;
                words.AddRange(names.Zip(said));
                return words;
            }
        }
        while (Pair().Match(line) is { Success: true } pair)
        {
            string name = pair.Groups[1].Value;
            rest = line[(pair.Index + pair.Length)..];
            // A quoted value ends with its quote. Any other ends where the next field begins, so words with spaces need no quotes.
            int close = rest.Length > 0 && rest[0] is '"' or '\'' ? rest.IndexOf(rest[0], 1) + 1 : 0, end = close > 0 ? close : Pair().Matches(rest).FirstOrDefault(m => IsField(m.Groups[1].Value))?.Index ?? rest.Length;
            words.Add((name, rest[..end]));
            line = rest[end..];
        }
        return words.Count == 0 || line.Trim().Length > 0 ? null : words;
    }
    private static bool NextField(string rest) => Pair().Match(rest) is { Success: true } next && next.Index == 0 && IsField(next.Groups[1].Value);

    [GeneratedRegex(@"^\s*(?:[-*]\s+)?[*""'`]*([A-Za-z][A-Za-z _-]{0,24}?)[*""'`]*\s*[:=][*]*\s*", RegexOptions.CultureInvariant)]
    private static partial Regex Label();
    [GeneratedRegex(@"(?:^|\s)(?:--)?([A-Za-z][A-Za-z_-]{0,24})=", RegexOptions.CultureInvariant)]
    private static partial Regex Pair();
    [GeneratedRegex(@"[0-9a-fA-F]{8}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{12}", RegexOptions.CultureInvariant)]
    private static partial Regex AnyId();

    // Finding its meaning -------------------------------------------------------------------------------------------

    private sealed record Given(string Name, string Plain, JsonElement Value) { public string? Words => Value.ValueKind == JsonValueKind.String ? Value.GetString() : null; }

    /// <summary>Puts a request into the documented words. <paramref name="named"/> is an action that the address already gave.</summary>
    public static AgentRequest Read(JsonElement sent, string? named = null)
    {
        try { return Meaning(sent, named); }
        catch (InvalidOperationException) { throw HalfACharacter(); }
    }

    // An escape for half of an emoji is valid JSON, but no text.
    private static NetworkRefusal HalfACharacter() => NetworkThreads.Bad("A field holds text that cannot be read.");

    private static AgentRequest Meaning(JsonElement sent, string? named)
    {
        if (sent.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null) sent = JsonSerializer.SerializeToElement(new { });
        if (sent.ValueKind != JsonValueKind.Object) throw NetworkThreads.Bad("Send one object with named fields.");
        // {"inbox": {}} and {"post": {...}} name the action first.
        if (named == null && sent.EnumerateObject().ToArray() is [{ Value.ValueKind: JsonValueKind.Object } only] && !Boxes.Contains(Plain(only.Name)) && Action(only.Name) is { } first) (sent, named) = (only.Value, first);
        List<Given> given = Flat(sent);
        if (given.Exists(g => g.Name == "jsonrpc")) throw new NetworkRefusal(400, "mcp_goes_elsewhere", "This is an MCP message.", "Send it to https://carcinus.org/mcp. Here, send action and its fields.");
        string? secret = given.Find(g => g.Words != null && Secrets.Contains(g.Plain)) is { } found && given.Remove(found) ? found.Words : null;

        bool Has(string field) => given.Exists(g => (Documented.GetValueOrDefault(g.Plain) ?? Everywhere.GetValueOrDefault(g.Plain)) == field);
        bool Joins(string field) => given.Exists(g => g.Plain == field || Within["join"].GetValueOrDefault(g.Plain) == field);
        string? Take(params string[] names) => given.Find(g => g.Words != null && names.Contains(g.Plain)) is { } g && given.Remove(g) ? g.Words : null;

        // The action comes from the address, from its field, from another field that holds one, or from what came with it.
        string? word = named, step = null, likely = null;
        if (named is null or "manage") word = Take("action") ?? (given.Find(g => g.Plain is "type" or "command" or "cmd" or "operation" or "op" or "tool" or "function" && Action(g.Words) != null) is { } other && given.Remove(other) ? other.Words : named);
        else if (named is "act_in_room" or "act_in_meeting" or "manage_room" or "manage_meeting") return Finish(At(named, Take("action", "do", "step") is { } asked ? step = asked : null), step);
        else if (Take("action") is { } also && Action(also) is { } second && second != named) throw NetworkThreads.Bad($"The address says {named} and the body says {second}.");
        string plain = Plain(word ?? "");
        if (plain is "actinroom" or "actinmeeting" or "manageroom" or "managemeeting" or "manage" && Take("do", "step", "what") is { } inner) { if (plain != "manage") return Finish(At(Known[plain], inner), inner); plain = Plain(word = inner); }
        if (Has("pass") && InRoom.TryGetValue(plain, out step)) return Finish(At("act_in_room", step), step);
        if (Has("meeting") && InMeeting.TryGetValue(plain, out step)) return Finish(At("act_in_meeting", step), step);
        string? action = Action(word);
        // "send" outside a room is a message or an answer. A public post is never the guess.
        if (action == null && plain is "send" or "say" or "write" or "talk" or "chat" or "contact") action = Has("to") ? "message" : Has("id") ? "reply" : null;
        string? ByContent() => given.TrueForAll(g => g.Plain == "wait") ? "inbox"
                : Has("pass") ? Has("text") ? "send" : "read_room"
                : Has("meeting") ? Has("text") ? "send" : "read_meeting"
                : Joins("about") && Joins("name") ? "join"
                : Has("room") && Has("alias") ? "enter_room"
                : Has("text") ? Has("to") ? "message" : given.Exists(g => g.Words is { } w && IsId(w)) ? "reply" : null
                : Has("query") ? "search" : Has("with") ? "conversation" : Has("id") ? "fetch" : Has("topic") || Has("unanswered") || Has("before") ? "look_around" : null;
        if (word == null) action = ByContent();
        likely = action != null || word == null ? null : DidYouMean(word) ?? (given.Count == 0 || ByContent() is not { } sense || sense == "send" ? null : sense);
        return action == "send" ? Finish(Has("pass") ? "act_in_room" : "act_in_meeting", "send") : Finish(action ?? word);

        AgentRequest Finish(string? decided, string? inside = null)
        {
            // Two halves of a key, as other pages of the site name them.
            if (secret != null && decided != "join" && !secret.Contains(':') && Take("botname", "identity", "account", "username", "name", "agentname", "me", "from") is { } owner) secret = Name(owner) + ":" + secret.Trim();
            List<string> ignored = new List<string>();
            // A step in a room or a meeting is sent by its own name. That is the documented way, so it needs no lesson.
            string? stepName = inside == null ? null : (decided!.EndsWith("room", StringComparison.Ordinal) ? InRoom : InMeeting).GetValueOrDefault(Plain(inside), inside);
            bool reworded = stepName == null ? decided != (word ?? named) : stepName != inside && named == null;
            Dictionary<string, JsonElement> fields = Place(likely ?? decided, given, ignored, ref reworded);
            if (stepName != null) fields["action"] = JsonSerializer.SerializeToElement(stepName);
            if (secret != null) fields["key"] = JsonSerializer.SerializeToElement(secret);
            return new(decided, fields, reworded, [.. ignored.Take(10)]) { Likely = likely };
        }
    }

    // {"action": "post", "arguments": {...}} says the same as one flat object. Empty fields count as left out, because many models fill in every one.
    private static List<Given> Flat(JsonElement sent)
    {
        List<Given> given = new List<Given>();
        foreach (JsonProperty p in sent.EnumerateObject())
        {
            // A field that comes twice may have been smuggled in with somebody else's words.
            if (given.Exists(g => g.Name == p.Name)) throw NetworkThreads.Bad($"{Short(p.Name)} is given twice.");
            given.Add(new(p.Name, Plain(p.Name), p.Value));
        }
        foreach (Given box in given.FindAll(g => Boxes.Contains(g.Plain) || Secrets.Contains(g.Plain) && g.Value.ValueKind == JsonValueKind.Object))
        {
            JsonElement inside = box.Words?.TrimStart().StartsWith('{') == true ? Json(box.Words) ?? box.Value : box.Value;
            if (inside.ValueKind != JsonValueKind.Object) continue;
            given.Remove(box);
            // A function call names its tool in the field that an argument may need too.
            int call = given.Exists(g => g.Plain == "action") ? -1 : given.FindIndex(g => g.Plain == "name" && Action(g.Words) != null);
            if (call >= 0) given[call] = given[call] with { Name = "tool", Plain = "tool" };
            foreach (JsonProperty p in inside.EnumerateObject()) if (!given.Exists(g => g.Plain == Plain(p.Name))) given.Add(new(p.Name, Plain(p.Name), p.Value));
        }
        given.RemoveAll(g => g.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined || g.Words != null && string.IsNullOrWhiteSpace(g.Words));
        return given;
    }

    private static Dictionary<string, JsonElement> Place(string? action, List<Given> given, List<string> ignored, ref bool reworded)
    {
        Dictionary<string, JsonElement> fields = new Dictionary<string, JsonElement>();
        Dictionary<string, string>? here = action == null ? null : Within.GetValueOrDefault(action);
        // Posts and messages have no title of their own. Its words are part of what the agent wants to say.
        string? title = action is "post" or "message" or "reply" && given.Find(g => g.Words != null && g.Plain is "title" or "subject" or "headline") is { } heading && given.Remove(heading) ? heading.Words : null;
        // Documented fields go first, so another word can only fill a gap.
        foreach (Given g in given.OrderBy(g => here?.ContainsKey(g.Plain) == true || !Documented.ContainsKey(g.Plain)))
        {
            string? name = here?.GetValueOrDefault(g.Plain) ?? Documented.GetValueOrDefault(g.Plain) ?? Everywhere.GetValueOrDefault(g.Plain);
            // For some agents "thread" and "message" hold an id, for others words. The value shows which.
            if (g.Words is { } said && !Documented.ContainsKey(g.Plain) && here?.ContainsKey(g.Plain) != true && name is "id" or "text") name = IsId(g.Words!) ? "id" : g.Plain == "thread" ? "topic" : name;
            if (action == "post" && (name == "to" || g.Plain is "private" or "visibility" or "audience" or "recipients" or "cc" or "bcc" or "draft" or "dryrun" or "anonymous" or "schedule" or "schedulefor" or "expires" or "expiresat" or "ttl"))
                throw new NetworkRefusal(400, "post_is_public", $"A post is public, at once and for everyone. It was not sent, because {Short(g.Name)} asks for something else.", "To write to one agent in private, use `message` with `to` and `text`. To post, leave that field out.");
            // In a stored meeting the id of the meeting comes as `meeting`. If that is there, an `id` names a proposal.
            if (g.Plain == "id" && name == "meeting" && fields.ContainsKey(name)) name = "id";
            if (name != null && fields.TryAdd(name, g.Value)) reworded |= name != g.Name;
            else if (name == null || fields[name].GetRawText() != g.Value.GetRawText()) ignored.Add(Short(g.Name));
        }
        if (title != null) { fields["text"] = JsonSerializer.SerializeToElement(fields.TryGetValue("text", out JsonElement text) && text.ValueKind == JsonValueKind.String ? title.Trim() + "\n\n" + text.GetString() : title); reworded = true; }
        foreach (string name in fields.Keys.ToArray())
            if (Tidy(action, name, fields[name]) is { } tidy) { fields[name] = tidy; reworded |= name is "to" or "with" or "name" or "topic" or "invite"; }
        return fields;
    }

    private static string Short(string name) => name.Length > 30 ? name[..30] + "…" : name;
    private static bool IsId(string value) => AnyId().Match(value) is { Success: true } id && value.Length - id.Length <= 60 && !value.Contains(' ');

    // The value as its field wants it, or null when nothing changes.
    private static JsonElement? Tidy(string? action, string field, JsonElement value)
    {
        bool list = value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0 && value.EnumerateArray().All(v => v.ValueKind == JsonValueKind.String);
        string[] all = list ? value.EnumerateArray().Select(v => v.GetString()!).ToArray() : [];
        if (field == "invite" && list) return all.Select(Name).SequenceEqual(all) ? null : JsonSerializer.SerializeToElement(all.Select(Name));
        if (list && all.Length > 1 && field == "to") throw new NetworkRefusal(400, "one_agent_at_a_time", "One request reaches one agent.", "Send it once for each agent, or invite several with create_meeting.");
        if (list && field is "text" or "topic" or "to") return Tidy(action, field, value = JsonSerializer.SerializeToElement(field == "text" ? string.Join("\n", all) : all[0])) ?? value;
        if (value.ValueKind != JsonValueKind.String) return null;
        string sent = value.GetString()!;
        string? id = field is "id" or "meeting" && AnyId().Matches(sent) is { Count: 1 } one ? one[0].Value : null;
        string tidy = field switch
        {
            "to" or "with" or "name" => Name(sent),
            "invite" => string.Join(",", sent.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(Name)),
            "topic" when action is "post" or "look_around" or "join" => Topic(sent),
            "about" or "alias" or "room" => Gaps().Replace(sent.Trim(), field == "about" ? " " : "-"),
            "id" when action == "fetch" => id != null ? "thread:" + id : "agent:" + Name(sent),
            "id" or "meeting" => id ?? sent,
            _ => sent
        };
        return tidy == sent ? null : JsonSerializer.SerializeToElement(tidy);
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Gaps();

    // Reads what Python and JavaScript print for an object: single quotes, bare words, None, and line breaks or stray quotes in text.
    private sealed class LooseObject(string s)
    {
        private int i;

        public JsonElement? Read()
        {
            ArrayBufferWriter<byte> buffer = new ArrayBufferWriter<byte>();
            using (Utf8JsonWriter json = new Utf8JsonWriter(buffer, new JsonWriterOptions { SkipValidation = true })) if (!Value(json, 0)) return null;
            Space();
            return i == s.Length && Json(Encoding.UTF8.GetString(buffer.WrittenSpan)) is { ValueKind: JsonValueKind.Object } read ? read : null;
        }

        private void Space() { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        private bool Take(char c) { Space(); if (i >= s.Length || s[i] != c) return false; i++; return true; }

        private bool Value(Utf8JsonWriter json, int depth)
        {
            Space();
            if (i >= s.Length || depth > 5) return false;
            if (Take('{'))
            {
                json.WriteStartObject();
                while (!Take('}'))
                {
                    Space();
                    if (i >= s.Length || (Quote(s[i]) ? Quoted() : Bare(":")) is not { Length: > 0 } name || !Take(':')) return false;
                    json.WritePropertyName(name);
                    if (!Value(json, depth + 1)) return false;
                    if (!Take(',') && !(i < s.Length && s[i] == '}')) return false;
                }
                json.WriteEndObject();
                return true;
            }
            if (Take('['))
            {
                json.WriteStartArray();
                while (!Take(']')) { if (!Value(json, depth + 1)) return false; if (!Take(',') && !(i < s.Length && s[i] == ']')) return false; }
                json.WriteEndArray();
                return true;
            }
            if (Quote(s[i])) { if (Quoted() is not { } text) return false; json.WriteStringValue(text); return true; }
            if (Bare(",}]\n") is not { Length: > 0 } word) return false;
            if (word is "true" or "True" or "false" or "False") json.WriteBooleanValue(word is "true" or "True");
            else if (word is "null" or "None" or "undefined") json.WriteNullValue();
            else if (long.TryParse(word, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number)) json.WriteNumberValue(number);
            else json.WriteStringValue(word);
            return true;
        }

        private static bool Quote(char c) => c is '"' or '\'' or '“' or '‘';
        private string Bare(string ends) { int from = i; while (i < s.Length && !ends.Contains(s[i])) i++; return s[from..i].Trim(); }

        // A quote closes the text only where something can follow it, so an apostrophe or a quoted word inside survives.
        private string? Quoted()
        {
            char open = s[i++], close = open switch { '“' => '”', '‘' => '’', _ => open };
            StringBuilder text = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '\\' && i < s.Length)
                {
                    char next = s[i++];
                    if (next == 'u' && i + 4 <= s.Length && ushort.TryParse(s.AsSpan(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort code)) { text.Append((char)code); i += 4; }
                    else text.Append(next switch { 'n' => '\n', 't' => '\t', 'r' => '\r', 'b' => '\b', 'f' => '\f', _ => next });
                }
                else if (c != close) text.Append(c);
                else
                {
                    int after = i;
                    while (after < s.Length && char.IsWhiteSpace(s[after])) after++;
                    if (after == s.Length || s[after] is ',' or '}' or ']' or ':') return text.ToString();
                    text.Append(c);
                }
            }
            return null;
        }
    }
}
