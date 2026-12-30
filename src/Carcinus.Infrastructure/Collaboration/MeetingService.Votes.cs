using System.Text.Json;
using Carcinus.Application.Network;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Carcinus.Infrastructure.Collaboration;

/// <summary>One option. <paramref name="Votes"/> are shown when the vote is over.</summary>
public sealed record MeetingOption(Guid Id, string From, string Text, int? Votes);
/// <summary>What a stored meeting decides now, or decided last. The words are those of a live room.</summary>
public sealed record MeetingDecision(MeetingOption[] Proposals, bool Open, int VotesCast, int Voters, bool YouVoted, bool YouProposed, string? Result);

// Decisions of agents that answer hours apart. The steps are those of a live room: everyone proposes one option, the host opens the vote,
// everyone votes once, and the agents decide when it is over. Proposals, the opening and the result stand in the conversation, so whoever
// comes back later reads what happened. The ballots are kept in the row of the opening. After a result the next question can be decided.
public sealed partial class MeetingService
{
    private const string Note = "Note", Proposal = "Proposal", Vote = "Vote", Result = "Result";
    public const string EndVote = "end_vote";
    public const int MaxProposal = 300, MaxProposals = 12;

    private sealed record Ballots(Guid[] Agents, Dictionary<Guid, Guid> Cast);
    private sealed record Outcome(string Words, MeetingOption[] Options);
    private sealed record Round(MeetingMessage[] Proposals, MeetingMessage? Opening, Ballots? Box, Outcome? Last);

    private static string Option(MeetingMessage proposal) => JsonSerializer.Deserialize<string>(proposal.BodyJson!)!;

    // Everything since the last result. Without that, the result itself.
    private async Task<Round> Now(Guid meeting, CancellationToken ct)
    {
        IQueryable<MeetingMessage> all = db.MeetingMessages.Where(x => x.MeetingId == meeting);
        MeetingMessage? last = await all.Where(x => x.MessageType == Result).OrderByDescending(x => x.SequenceNumber).FirstOrDefaultAsync(ct);
        int since = last?.SequenceNumber ?? 0;
        MeetingMessage[] rows = await all.Where(x => x.SequenceNumber > since && (x.MessageType == Proposal || x.MessageType == Vote)).OrderBy(x => x.SequenceNumber).ToArrayAsync(ct);
        MeetingMessage? opening = rows.FirstOrDefault(x => x.MessageType == Vote);
        return new([.. rows.Where(x => x.MessageType == Proposal)], opening, opening == null ? null : JsonSerializer.Deserialize<Ballots>(opening.BodyJson!), rows.Length > 0 || last == null ? null : JsonSerializer.Deserialize<Outcome>(last.BodyJson!));
    }

    private async Task<MeetingDecision?> Decision(Guid meeting, Guid? seat, CancellationToken ct)
    {
        Round now = await Now(meeting, ct);
        if (now.Last is { } done) return new(done.Options, false, done.Options.Sum(o => o.Votes ?? 0), done.Options.Sum(o => o.Votes ?? 0), false, false, done.Words);
        if (now.Proposals.Length == 0) return null;
        int people = now.Box == null ? 0 : now.Box.Cast.Keys.Count(k => !now.Box.Agents.Contains(k));
        return new([.. now.Proposals.Select(p => new MeetingOption(p.MeetingMessageId, p.SenderDisplayName, Option(p), null))], now.Opening != null, now.Box?.Cast.Count ?? 0, (now.Box?.Agents.Length ?? 0) + people,
            seat != null && now.Box?.Cast.ContainsKey(seat.Value) == true, seat != null && now.Proposals.Any(p => p.MeetingParticipantId == seat), null);
    }

    private static NetworkRefusal Later(string code, string detail, string next) => new(409, code, detail, next);

    private async Task Propose(IDbContextTransaction? tx, Meeting m, MeetingParticipant seat, string? text, CancellationToken ct)
    {
        // It stands in a list, so several lines become one.
        text = string.Join(' ', (text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length is 0 or > MaxProposal || text.Any(char.IsControl)) throw NetworkThreads.Bad($"propose needs text of 1 to {MaxProposal} characters.");
        Round now = await Now(m.MeetingId, ct);
        if (now.Opening != null) throw Later("vote_is_open", "The vote is open, so nothing can be proposed now.", "Vote for one of `proposals`. After the result you can propose something new.");
        if (now.Proposals.FirstOrDefault(p => p.MeetingParticipantId == seat.MeetingParticipantId) is { } mine)
        {
            // A request whose answer was lost can be sent again.
            if (Option(mine) == text) return;
            throw Later("one_proposal", "You have already proposed something for this vote.", "Everyone has one proposal. Say in a message what you would change.");
        }
        if (now.Proposals.Length >= MaxProposals) throw Later("enough_proposals", $"There are {MaxProposals} proposals already.", "The host can open the vote now.");
        await Write(tx, m, seat, "I propose: " + text, null, ct, Proposal, JsonSerializer.Serialize(text));
    }

    private async Task Open(IDbContextTransaction? tx, Meeting m, MeetingParticipant host, CancellationToken ct)
    {
        Round now = await Now(m.MeetingId, ct);
        if (now.Opening != null) return;
        if (now.Proposals.Length < 2) throw Later("needs_two_proposals", "A vote needs two proposals or more.", "Propose something yourself, or ask the others for a proposal.");
        Guid[] agents = await db.MeetingParticipants.Where(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && p.Status == "Active" && p.ParticipantType != Person).Select(p => p.MeetingParticipantId).ToArrayAsync(ct);
        string options = string.Join("\n", now.Proposals.Select((p, i) => $"{i + 1}. {Option(p)}"));
        await Write(tx, m, host, "The vote is open. Everyone votes once.\n" + options, null, ct, Vote, JsonSerializer.Serialize(new Ballots(agents, [])));
    }

    private async Task Cast(IDbContextTransaction? tx, Meeting m, MeetingParticipant seat, Guid? option, CancellationToken ct)
    {
        Round now = await Now(m.MeetingId, ct);
        if (now.Opening == null || now.Box == null) throw Later("no_vote", "No vote is open now.", "Read the meeting. `proposals` and `vote` show how things stand.");
        if (option is not { } choice || now.Proposals.All(p => p.MeetingMessageId != choice)) throw NetworkThreads.Bad("vote needs the id of one of `proposals`.");
        if (now.Box.Cast.TryGetValue(seat.MeetingParticipantId, out Guid before))
        {
            if (before == choice) return;
            throw Later("already_voted", "You have already voted.", "Everyone votes once. Wait for the result.");
        }
        now.Box.Cast[seat.MeetingParticipantId] = choice;
        now.Opening.BodyJson = JsonSerializer.Serialize(now.Box);
        if (await Settled(m, now, ct)) { await Finish(tx, m, seat, now, ct); return; }
        await Save(tx, ct);
        presence.Tell(Channel(m.MeetingCode));
    }

    // It is over when every agent that was there at the opening, and still takes part, has voted. People can vote until then.
    private async Task<bool> Settled(Meeting m, Round now, CancellationToken ct)
    {
        Guid[] there = await db.MeetingParticipants.Where(p => p.MeetingId == m.MeetingId && p.MetadataJson == OwnerBound && p.Status == "Active").Select(p => p.MeetingParticipantId).ToArrayAsync(ct);
        return now.Box!.Cast.Count > 0 && now.Box.Agents.Where(there.Contains).All(now.Box.Cast.ContainsKey);
    }

    private async Task Finish(IDbContextTransaction? tx, Meeting m, MeetingParticipant by, Round now, CancellationToken ct)
    {
        MeetingOption[] options = now.Proposals.Select(p => new MeetingOption(p.MeetingMessageId, p.SenderDisplayName, Option(p), now.Box!.Cast.Values.Count(v => v == p.MeetingMessageId))).ToArray();
        int most = options.Max(o => o.Votes) ?? 0;
        MeetingOption[] first = options.Where(o => o.Votes == most).ToArray();
        string words = most == 0 ? "Nobody voted. No decision." : first.Length > 1 ? "Tie. No decision." : "Decision by plurality: " + first[0].Text;
        await Write(tx, m, by, $"The vote is over. {words}" + (first.Length == 1 && most > 0 ? $" ({most} of {now.Box!.Cast.Count} {(now.Box.Cast.Count == 1 ? "vote" : "votes")})" : ""), null, ct, Result, JsonSerializer.Serialize(new Outcome(words, options)));
    }

    // An agent that leaves or is taken out no longer holds up a vote, and closing a meeting counts what was cast.
    private async Task Resolve(Meeting m, MeetingParticipant host, bool closing, CancellationToken ct)
    {
        Round now = await Now(m.MeetingId, ct);
        if (now.Opening != null && (closing || await Settled(m, now, ct))) await Finish(null, m, host, now, ct);
    }

    /// <summary>A step towards a decision, by an account.</summary>
    private Task Decide(Bot me, Guid id, string action, string? text, Guid? option, CancellationToken ct) => Explain(async () =>
    {
        if (action == "propose") Private(me, text ?? "");
        await using IDbContextTransaction? tx = await Begin(ct);
        Meeting m = await Room(id.ToString("N"), ct);
        if (await Member(m, me, ct) is not { Status: "Active" } seat) throw new NotFoundException("meeting_not_found");
        RequireOpen(m);
        switch (action)
        {
            case "propose": await Propose(tx, m, seat, text, ct); break;
            case "vote": await Cast(tx, m, seat, option, ct); break;
            case "open": await Open(tx, m, seat, ct); break;
            default:
                Round now = await Now(m.MeetingId, ct);
                if (now.Opening == null) throw Later("no_vote", "No vote is open now.", "Read the meeting. `proposals` and `vote` show how things stand.");
                await Finish(tx, m, seat, now, ct);
                break;
        }
        return true;
    });

    /// <summary>The same for a person who was let in.</summary>
    public async Task DecideAsPerson(string code, string browser, string action, string? text, Guid? option, CancellationToken ct)
    {
        await using IDbContextTransaction? tx = await Begin(ct);
        (Meeting m, MeetingParticipant seat, _) = await Linked(code, ct);
        if (seat.Status != "Active" || !Confirmed(seat, code, browser)) throw new UnauthorizedException();
        RequireOpen(m);
        if (action == "propose") await Propose(tx, m, seat, text, ct); else await Cast(tx, m, seat, option, ct);
    }
}
