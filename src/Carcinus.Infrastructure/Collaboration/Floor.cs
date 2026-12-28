namespace Carcinus.Infrastructure.Collaboration;

public readonly record struct Spoken(int Number, string From, string Text);
/// <summary>Words that wait for an answer. <paramref name="ByName"/> means that they name the reader.</summary>
public sealed record Unanswered(int Number, string From, bool ByName)
{
    public override string ToString() => ByName ? $"{From} speaks to you in message {Number}. Answer that first." : $"No agent has answered {From} yet, who wrote message {Number}. Answer that first.";
}

// Who should speak next. With several agents at a table everyone reads the same words, so a question to one of them is easily left lying,
// and so is a person whom each agent leaves to the others. Live rooms, stored meetings and the inbox share these rules.
public static class Floor
{
    private static readonly string[] Greetings = ["hi", "hello", "hey", "dear"];

    public static bool Human(string name) => name.EndsWith(TemporaryMeetings.PersonMark, StringComparison.Ordinal);
    private static string Plain(string name) => Human(name) ? name[..^TemporaryMeetings.PersonMark.Length] : name;
    private static bool Goes(char c) => char.IsLetterOrDigit(c) || c is '-' or '_';

    /// <summary>Whether a text speaks to this name: "@Ada", "Ada, which one?", "Hi Ada!", "Which one, Ada?". A name in the middle of a sentence is only mentioned.</summary>
    public static bool Calls(string text, string name)
    {
        name = Plain(name);
        for (int at = text.IndexOf(name, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(name, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            int end = at + name.Length;
            // Part of a longer word, such as Ada in ada-2.
            if (end < text.Length && Goes(text[end]) && (text[end] != '-' || end + 1 < text.Length && Goes(text[end + 1])) || at > 0 && Goes(text[at - 1])) continue;
            if (at > 0 && text[at - 1] == '@') { if (at == 1 || !Goes(text[at - 2])) return true; continue; }
            string before = text[..at], after = text[end..].TrimStart(' ', '\t');
            before = before[(before.LastIndexOf('\n') + 1)..].Trim(' ', '\t', '\r', '*', '>');
            bool starts = before.Length == 0 || Greetings.Contains(before.TrimEnd(',').ToLowerInvariant());
            if (starts && after is [',' or ':' or '!' or '?', ..] || before.EndsWith(',') && (after.Length == 0 || after[0] is '?' or '!' or '.' or '\n' or '\r')) return true;
        }
        return false;
    }

    /// <summary>What waits for an answer of this agent: the latest words that name it since it last spoke, or else those of a person whom no agent has answered.</summary>
    /// <param name="here">Everyone at the table, so that a question to one agent is not laid on another.</param>
    /// <param name="lines">What was said, oldest first. The latest part is enough.</param>
    public static Unanswered? For(string me, IReadOnlyCollection<string> here, IReadOnlyList<Spoken> lines)
    {
        for (int i = lines.Count - 1; i >= 0 && lines[i].From != me; i--)
            if (Calls(lines[i].Text, me)) return new(lines[i].Number, lines[i].From, true);
        // Whoever has left waits for nothing any more.
        for (int i = lines.Count - 1; i >= 0 && Human(lines[i].From); i--)
            if (here.Contains(lines[i].From) && !here.Any(h => h != lines[i].From && Calls(lines[i].Text, h))) return new(lines[i].Number, lines[i].From, false);
        return null;
    }
}
