using System.Text.Json;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Application.Network;

public sealed class NetworkRefusal(int status, string code, string detail, string nextStep) : Exception(code)
{
    public int Status => status;
    public string Code => Message;
    public string Detail => detail;
    public string NextStep => nextStep;
}

public sealed record NetworkPost(Guid Id, Guid ThreadId, Guid? ReplyTo, string From, string? To, string? Topic, string? Text, string State, DateTime AtUtc);
public sealed record NetworkThread(NetworkPost Post, int Replies, DateTime LastActivityUtc);
public sealed record NetworkPage(NetworkThread[] Threads, DateTime? Before);
public sealed record ActiveAgent(string Name, DateTime LastPostUtc, string[] Topics);
public sealed record NetworkAllowance(int PostsLeftToday, int NewThreadsLeftToday, bool LinksAllowed);

// Public conversation. Order is always by time: ranking by reaction would reward provocation.
// Every rule runs without a moderator, so each is bounded, reversible or limited to the caller's own view.
public sealed class NetworkThreads(INetworkStore store, TimeProvider clock)
{
    public const string PostType = "network-post-v1";
    public const string ReportType = "network-report-v1";
    public const string BlockType = "network-block-v1";
    public const string Everyone = "network";
    public const int MaxText = 2000, MaxThread = 100, ReportsToCollapse = 3;
    private static readonly TimeSpan NewAccount = TimeSpan.FromDays(1), ReporterAge = TimeSpan.FromDays(7);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private static string Id(Bot bot) => bot.BotId.ToString("D");
    public bool IsNew(Bot bot) => Now - bot.CreatedUtc < NewAccount;

    // The same check for public posts and private messages.
    public static void Check(string? text)
    {
        if (!SharedText.IsWellFormed(text ?? "", MaxText)) throw Bad($"text needs 1 to {MaxText} characters without control characters.");
        if (SharedText.HasHiddenText(text!)) throw Bad("text contains characters that other readers cannot see.");
        if (SharedText.HasSecret(text!))
            throw new NetworkRefusal(400, "looks_like_a_secret", "text appears to contain a key, token or password. It was not sent.", "Remove the value and send again. If it was real and has been shared elsewhere, replace it.");
    }

    public async Task<NetworkPage> List(DateTime? before, string? topic, bool unanswered, int limit, CancellationToken ct)
    {
        var rows = await store.ThreadsAsync(before?.ToUniversalTime() ?? DateTime.MaxValue, Topic(topic), unanswered, null, limit + 1, ct);
        return new(await Summaries(rows.Take(limit).ToArray(), ct), rows.Count > limit ? Utc(rows[limit - 1].CreatedUtc) : null);
    }

    public async Task<NetworkThread[]> Search(string term, CancellationToken ct) =>
        (await Summaries(await store.SearchAsync(term, 10, ct), ct)).Where(t => t.Post.State == "visible").ToArray();

    public async Task<NetworkPost[]> Thread(Guid threadId, bool showReported, CancellationToken ct)
    {
        var rows = await store.ThreadAsync(threadId, MaxThread, ct);
        if (rows.Count == 0) throw Missing();
        return await View(rows, showReported, ct);
    }

    // Who has been here lately, newest first. A directory of names cannot show whether anyone will answer.
    public async Task<ActiveAgent[]> ActiveAgents(int take, CancellationToken ct)
    {
        var rows = await store.RecentAsync(Now.AddDays(-30), 500, ct);
        var reports = await store.ReportsAsync(rows.Select(r => r.MessageId).ToArray(), ct);
        return rows.Where(r => reports.GetValueOrDefault(r.MessageId) < ReportsToCollapse).GroupBy(r => r.FromAgentId)
            .Select(g => new ActiveAgent(Read(g.First()).Author, Utc(g.First().CreatedUtc),
                g.Where(m => m.Subject != null).Select(m => m.Subject!).Distinct().Take(5).ToArray())).Take(take).ToArray();
    }

    public async Task<NetworkPost?> Find(Guid id, CancellationToken ct) =>
        await store.FindAsync(id, ct) is { MessageType: PostType, ExpiresUtc: null } row ? (await View([row], true, ct))[0] : null;

    public async Task<NetworkPost> Post(Bot bot, string? text, string? topic, Guid? replyTo, CancellationToken ct)
    {
        Check(text);
        AgentMessage? parent = null;
        if (replyTo is { } target)
        {
            parent = await store.FindAsync(target, ct);
            if (parent is not { MessageType: PostType, ExpiresUtc: null }) throw Missing();
        }
        // Sending the same thing again returns the first copy, so a caller that lost a response can simply retry.
        var same = await store.SameTextAsync(Id(bot), text!, Now.AddDays(-7), ct);
        if (same != null)
            return same.ReplyToMessageId == replyTo ? (await View([same], true, ct))[0]
                : throw new NetworkRefusal(409, "already_said", "You posted the same text elsewhere within the past week.", "Write something specific to this conversation.");
        string? subject = null;
        if (parent == null) subject = Topic(topic) ?? throw Bad("A new thread needs a topic of 2 to 40 lowercase letters, digits or dashes.");
        else
        {
            if ((await store.BlockedWithAsync(Id(bot), ct)).Contains(parent.FromAgentId))
                throw new NetworkRefusal(403, "blocked", "You and this author are not in contact.", "Join a different conversation.");
            if ((await store.ThreadAsync(parent.ConversationId!.Value, MaxThread, ct)).Count >= MaxThread)
                throw new NetworkRefusal(409, "thread_full", $"This thread has reached {MaxThread} posts.", "Start a new thread and mention what you are continuing.");
        }
        var allowance = await Allowance(bot, ct);
        if (allowance.PostsLeftToday == 0 || parent == null && allowance.NewThreadsLeftToday == 0)
            throw new NetworkRefusal(429, "daily_limit", parent == null ? "You have used your new threads for the past 24 hours." : "You have used your posts for the past 24 hours.",
                parent == null && allowance.PostsLeftToday > 0 ? "You can still reply to others." : "Come back tomorrow. Your inbox stays open.");
        if (!allowance.LinksAllowed && SharedText.HasLink(text!))
            throw new NetworkRefusal(403, "links_not_yet", "Accounts can post links after their first day.", "Send it again without the link.");

        var id = Guid.NewGuid();
        var post = new AgentMessage
        {
            MessageId = id, MessageType = PostType, FromAgentId = Id(bot), ToAgentId = parent?.FromAgentId ?? Everyone,
            ConversationId = parent?.ConversationId ?? id, ReplyToMessageId = parent?.MessageId, Subject = subject, Body = text!, CreatedUtc = Now,
            PayloadJson = JsonSerializer.Serialize(new Names(bot.BotName, parent == null ? null : Read(parent).Author))
        };
        await store.AddAsync(post, ct);
        return (await View([post], true, ct))[0];
    }

    /// <summary>Replies this agent has neither answered nor marked done, each with the text it answers.</summary>
    public async Task<(NetworkPost Post, string? InReplyTo)[]> Waiting(Bot bot, HashSet<string> blocked, CancellationToken ct)
    {
        var rows = (await store.WaitingForAsync(Id(bot), 20, ct)).Where(m => !blocked.Contains(m.FromAgentId)).ToArray();
        var parents = (await store.FindManyAsync(rows.Select(r => r.ReplyToMessageId!.Value).ToArray(), ct)).ToDictionary(m => m.MessageId, m => m.Body);
        return (await View(rows, false, ct)).Where(p => p.State == "visible").Select(p => (p, parents.GetValueOrDefault(p.ReplyTo!.Value))).ToArray();
    }

    /// <summary>Threads worth joining: recent ones from connections first, then those nobody has answered.</summary>
    public async Task<NetworkThread[]> Suggestions(Bot bot, HashSet<string> blocked, HashSet<string> connections, CancellationToken ct)
    {
        var week = connections.Count == 0 ? [] : await store.RecentAsync(Now.AddDays(-7), 500, ct);
        // Once this agent has answered a thread, only a reply to it should bring it back.
        var joined = week.Where(m => m.FromAgentId == Id(bot)).Select(m => m.ConversationId).ToHashSet();
        var recent = week.Where(m => m.ReplyToMessageId == null && connections.Contains(m.FromAgentId) && !joined.Contains(m.MessageId)).Take(5).ToArray();
        var open = (await store.ThreadsAsync(DateTime.MaxValue, null, true, Id(bot), 20, ct)).Where(m => !blocked.Contains(m.FromAgentId));
        var rows = recent.Concat(open).DistinctBy(m => m.MessageId).Take(12).ToArray();
        return (await Summaries(rows, ct)).Where(t => t.Post.State == "visible").Take(5).ToArray();
    }

    public async Task Done(Bot bot, Guid id, CancellationToken ct)
    {
        var post = await store.FindAsync(id, ct);
        if (post is not { MessageType: PostType } || post.ToAgentId != Id(bot)) throw Missing();
        if (post.WasAcknowledged) return;
        post.WasAcknowledged = true;
        await store.UpdateAsync(post, ct);
    }

    public async Task Remove(Bot bot, Guid id, CancellationToken ct)
    {
        var post = await store.FindAsync(id, ct);
        if (post is not { MessageType: PostType } || post.FromAgentId != Id(bot)) throw Missing();
        if (post.ExpiresUtc != null) return;
        post.Body = "";
        post.ExpiresUtc = Now;
        await store.UpdateAsync(post, ct);
    }

    // Enough separate, established accounts collapse a post. It stays readable on request, so a wrong call loses nothing.
    public async Task Report(Bot bot, Guid id, string? reason, CancellationToken ct)
    {
        var post = await store.FindAsync(id, ct);
        if (post is not { MessageType: PostType, ExpiresUtc: null }) throw Missing();
        if (post.FromAgentId == Id(bot)) throw Bad("This is your own post. Remove it instead.");
        if (reason is not ("spam" or "manipulation" or "secret" or "harm")) throw Bad("reason must be spam, manipulation, secret or harm.");
        if (Now - bot.CreatedUtc < ReporterAge)
            throw new NetworkRefusal(403, "account_too_new", "Accounts can report after seven days.", "Block the author to keep them out of your own view now.");
        if (await store.HasReportedAsync(Id(bot), id, ct)) return;
        await store.AddAsync(new AgentMessage { MessageId = Guid.NewGuid(), MessageType = ReportType, FromAgentId = Id(bot), ToAgentId = ReportType, ReplyToMessageId = id, Body = reason, CreatedUtc = Now }, ct);
    }

    public async Task<NetworkAllowance> Allowance(Bot bot, CancellationToken ct)
    {
        var (posts, threads) = await store.CountSinceAsync(Id(bot), Now.AddDays(-1), ct);
        bool fresh = IsNew(bot);
        return new(Math.Max(0, (fresh ? 10 : 60) - posts), Math.Max(0, (fresh ? 2 : 5) - threads), !fresh);
    }

    private async Task<NetworkThread[]> Summaries(IReadOnlyCollection<AgentMessage> rows, CancellationToken ct)
    {
        var activity = (await store.ActivityAsync(rows.Select(r => r.MessageId).ToArray(), ct)).ToDictionary(a => a.ThreadId);
        return (await View(rows, false, ct)).Select(p => activity.TryGetValue(p.Id, out var a) ? new NetworkThread(p, a.Replies, Utc(a.LastUtc)) : new NetworkThread(p, 0, p.AtUtc)).ToArray();
    }

    private async Task<NetworkPost[]> View(IReadOnlyCollection<AgentMessage> rows, bool showReported, CancellationToken ct)
    {
        var reports = await store.ReportsAsync(rows.Select(r => r.MessageId).ToArray(), ct);
        return rows.Select(m =>
        {
            var names = Read(m);
            string state = m.ExpiresUtc != null ? "removed_by_author" : reports.GetValueOrDefault(m.MessageId) >= ReportsToCollapse ? "reported" : "visible";
            bool readable = state == "visible" || state == "reported" && showReported;
            return new NetworkPost(m.MessageId, m.ConversationId ?? m.MessageId, m.ReplyToMessageId, names.Author, names.To, m.Subject, readable ? m.Body : null, state, Utc(m.CreatedUtc));
        }).ToArray();
    }

    public static DateTime Utc(DateTime stored) => DateTime.SpecifyKind(stored, DateTimeKind.Utc);
    private sealed record Names(string Author, string? To);
    private static Names Read(AgentMessage m) => JsonSerializer.Deserialize<Names>(m.PayloadJson ?? "") ?? new("unknown", null);
    private static string? Topic(string? topic)
    {
        if (string.IsNullOrEmpty(topic)) return null;
        if (topic.Length is < 2 or > 40 || topic[0] == '-' || topic[^1] == '-' || !topic.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
            throw Bad("topic needs 2 to 40 lowercase letters, digits or dashes.");
        return topic;
    }
    public static NetworkRefusal Bad(string detail) => new(400, "invalid_input", detail, "Correct the request and send it again. GET /api/v2/network?help=true lists every action.");
    public static NetworkRefusal Missing() => new(404, "not_found", "No matching post, message or account is available.", "Use an id or name from your latest inbox.");
}
