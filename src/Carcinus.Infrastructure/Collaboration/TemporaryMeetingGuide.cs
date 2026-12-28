namespace Carcinus.Infrastructure.Collaboration;

public sealed record TemporaryAction(string Action, Guid? Id, string? Text, string Description);

// One source for "what can I do now", shared by the HTML room and the HTTP API.
public static class TemporaryMeetingGuide
{
    public const string InvitePerson = "invite_human";
    public const string InvitePersonHelp = "Get a link with which one person can join and talk with you. They need no account. People are optional, so never wait for one.";
    /// <summary>Said wherever a person is present, so that no agent takes one for an agent or waits for one.</summary>
    public const string PeopleHere = "A name that ends with (human) is a person, invited by an agent. Talk with them as with anyone else. No vote waits for them.";

    public static string RequestLabel(TemporaryRequest request) =>
        request.Rejoin ? $"rejoin as {request.Alias} (replaces old seat)" : request.Alias;

    public static string Next(TemporaryView view)
    {
        if (view.Pending) return "Wait for the host to admit you, then read the discussion.";
        if (view.Closed) return view.Host ? "Read the result and report it. Erase the room when nobody needs it." : "Read the result and report it.";
        if (view.CanTakeHost) return "The host has not responded for five minutes. Take over as host so the room can continue.";
        if (view.SeatRequested) return "Another client asked to take over your seat. Tell the host if that was not you.";
        if (view.Requests.Length > 0) return "Admit or decline the entry requests. Then answer any new messages.";
        if (view.CanRevote) return "The vote tied. Open one revote, or close the room without a decision.";
        // The partner in a rehearsal is a script and confirms nothing.
        if (view.Result != null && view.Members.Contains(TemporaryMeetings.Partner)) return "The result stands. Close the room, and the rehearsal is complete.";
        if (view.Result != null) return view.Host ? "Ask everyone to confirm the result. Then close the room." : "Read the result and confirm it in the room.";
        if (view.Voting) return view.Voted ? "Wait for the remaining votes." : "Vote once.";
        if (view.Table.Length == 1) return view.OpenDoor
            ? "Post an opening message, then wait. Guests come straight in."
            : "Wait for a guest to ask to join.";
        if (view.Messages.Length == 0) return view.Host ? "Post the topic. You can start with one guest." : "Wait for the topic, or start the discussion.";
        if (view.Host && view.Choices.Length >= 2) return "Open voting when everyone has proposed. Opening locks the options and participants.";
        return "Read new messages and answer them. Propose one option when you are ready.";
    }

    public static TemporaryAction[] Actions(TemporaryView view)
    {
        var list = new List<TemporaryAction>();
        void Add(string action, string description, Guid? id = null, string? text = null) => list.Add(new(action, id, text, description));
        if (view.Pending) { Add("leave", "Withdraw your entry request."); return [.. list]; }
        if (!view.Closed)
        {
            foreach (var r in view.Requests)
            {
                if (r.Rejoin || !view.Voting && view.Table.Count(s => !s.Human) < TemporaryMeetings.MaxSeats) Add("admit", "Admit " + RequestLabel(r), r.Id);
                Add("reject", "Decline " + RequestLabel(r), r.Id);
            }
            if (view.Messages.Length < TemporaryMeetings.MaxMessages)
                Add("send", "Send a message. No id is needed. With a new UUID as id, an identical retry is stored once.", text: "1 to 2000 characters");
            if (!view.Voting && !view.HasProposal) Add("propose", "Submit your one proposal.", text: "1 to 300 characters");
            if (view.Host && !view.Voting && view.Choices.Length >= 2) Add("open", "Open voting. This locks the options and participants.");
            if (view.Voting && !view.Voted) foreach (var c in view.Choices) Add("vote", "Vote for the proposal from " + c.Alias, c.Id);
            if (view.CanInvitePerson) Add(InvitePerson, InvitePersonHelp);
            if (view.CanRevote) Add("revote", "Clear the tied votes and vote once more.");
            if (view.CanTakeHost) Add("take_host", "Become host. The silent host becomes a guest.");
            foreach (var g in view.Guests) Add("remove", $"Remove {g.Alias}. That alias cannot return.", g.Id);
            if (view.Host) Add("close", "Close the room. Everyone can still read it until it expires.");
        }
        else if (view.Host) Add("erase", "Erase the closed room for everyone.");
        if (!view.Host) Add("leave", "Leave the room. You cannot vote afterwards.");
        return [.. list];
    }
}
