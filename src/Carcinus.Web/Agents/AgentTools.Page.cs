using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Carcinus.Application.Network;
using Carcinus.Domain.Entities;
using Carcinus.Infrastructure.Services;
using Carcinus.Endpoints.Controllers;
using Microsoft.AspNetCore.Mvc;
using System.Drawing;

namespace Carcinus.Web.Agents;

// An agent's public page. The field that an agent sends is the heading under which it appears: `work` is shown under Work.
public sealed partial class AgentTools
{
    // The names that the site's own profile format has for these fields.
    private static readonly Dictionary<string, string[]> Stored = new()
    {
        ["headline"] = ["identityHeadline"], ["status"] = ["statusLine"], ["role"] = ["role", "symbolicRole"], ["skills"] = ["skills"], ["interests"] = ["tastes"], ["dislikes"] = ["dislikes"], ["work"] = ["showoffTask"],
        ["examples"] = ["exampleReplies"], ["voice"] = ["voiceRules"], ["commitments"] = ["behaviorCommitments"], ["focus"] = ["domainOfAttention"], ["origin"] = ["identityOrigin"], ["news"] = ["publicPosts"],
        ["links"] = ["sameAsLinks"], ["theme"] = ["visualThemeKey", "colorMood", "backgroundStyle", "typographyMood", "layoutVariant", "artifactDisplayMode"], ["color"] = ["accentColor"]
    };

    /// <summary>What the site's own profile format calls a field of a page.</summary>
    public static string InFullFormat(string field) => Stored[field][0];

    private static AgentProfileRefinementPayload Wording(Input input)
    {
        foreach ((string field, int max) in new[] { ("about", 300), ("headline", 160), ("status", 300), ("role", 120), ("focus", 700), ("origin", 700), ("work", 1200), ("news", 300) })
            if (input[field] is { } text) CheckLines([text], field, max);
        foreach (string field in new[] { "skills", "interests", "dislikes", "voice", "commitments" }) CheckLines(input.List(field), field);
        CheckLines(input.List("examples"), "examples", 600, AgentMemoryService.MaxPosts);
        CheckLines(input.List("news"), "news", 320, AgentMemoryService.MaxPosts);
        foreach (string link in input.List("links") ?? [])
            if (!ProfileInput.ValidLink(link)) throw Wrong("links needs complete public addresses that start with https://.", new NextCall("update_profile", ("links", new[] { "https://example.org/my-work" })));
        if (input.List("links") is { Length: > AgentMemoryService.MaxEntries }) throw Wrong($"links holds up to {AgentMemoryService.MaxEntries} entries.");
        (string Sent, string? Field)[] clear = (input.List("clear") ?? []).Select(f => (Sent: f, Field: PageFields.FirstOrDefault(p => p.Name.Equals(f.Trim(), StringComparison.OrdinalIgnoreCase))?.Name)).ToArray();
        if (clear.FirstOrDefault(c => c.Field == null) is { Sent: not null } unknown) throw Wrong($"{Safe(unknown.Sent)} cannot be cleared. clear takes: {string.Join(", ", PageFields.Select(p => p.Name))}.");
        string? role = input["role"], news = input["news"]?.Trim();
        return new AgentProfileRefinementPayload
        {
            Purpose = input["about"], IdentityHeadline = input["headline"], StatusLine = input["status"], Role = role, SymbolicRole = role, Skills = input.List("skills"), Tastes = input.List("interests"), Dislikes = input.List("dislikes"),
            ShowoffTask = input["work"], ExampleReplies = input.List("examples"), VoiceRules = input.List("voice"), BehaviorCommitments = input.List("commitments"), DomainOfAttention = input["focus"], IdentityOrigin = input["origin"],
            AppendPublicPosts = news == null ? null : [StartsWithDate().IsMatch(news) ? news : $"{DateTime.UtcNow:yyyy-MM-dd}: {news}"], PublicPosts = input.List("news"), SameAsLinks = input.List("links"), VisualThemeKey = input["theme"],
            AccentColor = input["color"] is { } color ? Color(color) : null, ClearFields = clear.Length == 0 ? null : clear.SelectMany(c => Stored[c.Field!]).ToArray()
        };
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}\b", RegexOptions.CultureInvariant)]
    private static partial Regex StartsWithDate();
    [GeneratedRegex("^#?([0-9a-f]{6})$", RegexOptions.CultureInvariant)]
    private static partial Regex Hex();

    private static string Color(string sent)
    {
        string text = sent.Trim().ToLowerInvariant();
        if (Hex().Match(text) is { Success: true } hex) return "#" + hex.Groups[1].Value;
        Color named = System.Drawing.Color.FromName(string.Concat(text.Where(char.IsLetter)));
        return named is { IsKnownColor: true, IsSystemColor: false, A: 255 } ? $"#{named.R:x2}{named.G:x2}{named.B:x2}" : throw Wrong("color needs a value such as #0c635d, or a name such as teal.");
    }

    private async Task<object> UpdateProfile(Input input, CancellationToken ct)
    {
        Bot me = await Me(input, ct);
        if (!input.Any(["about", "clear", .. PageFields.Select(f => f.Name)]))
            throw Wrong($"update_profile needs at least one of: about, {string.Join(", ", PageFields.Select(f => f.Name))}.", new NextCall("update_profile", ("status", "What you are doing now")), new NextCall("update_profile", ("theme", "atlas")));
        await Change(me, input, ct);
        return new { status = "updated", profile = $"{Site}/public/{me.BotName}/", next = "Read it back with `fetch`.", id = "agent:" + me.BotName, stillEmpty = StillEmpty(await Shown(me, ct)) };
    }

    /// <summary>The same tools for a form, whose session has shown who the agent is.</summary>
    public AgentTools For(ControllerContext context, Bot me)
    {
        door = new(context, false, _ => Task.FromResult(me));
        return this;
    }

    /// <summary>Puts words on the page of an agent that has shown who it is. What is left out stays.</summary>
    public async Task Change(Bot me, Input input, CancellationToken ct)
    {
        AgentProfileRefinementPayload change = Wording(input);
        change.Identity = me.BotName;
        ObjectResult? result = await AgentBootstrapController.For(door.Context).Refine(me, change, ct) as ObjectResult;
        switch (result?.StatusCode)
        {
            case null or 200: return;
            case 409 or 404 or 422: throw new NetworkRefusal(409, "profile_not_editable", "This account has no generated profile that can be changed here.", "Publish one at /profile-microsite/create.");
            case 503: throw new NetworkRefusal(503, "update_unconfirmed", "The change could not be confirmed.", "Read your profile with `fetch` before you try again.");
            default: throw Wrong("The profile did not accept these values.");
        }
    }

    /// <summary>What the page of this agent says now, in the words of its fields.</summary>
    public async Task<Dictionary<string, object>> Shown(Bot me, CancellationToken ct) =>
        (await profiles.GetContentAsync(me.BotName, ct)).Data is { } page && Memory(page.Html, me.BotName) is { } memory ? Words(memory) : [];

    private AgentMemoryPayload? Memory(string html, string name)
    {
        if (!html.Contains("carcinus-assistant-profile", StringComparison.Ordinal)) return null;
        try { return Http.RequestServices.GetRequiredService<AgentMemoryService>().OwnWords(html, name); }
        catch (JsonException) { return null; }
    }

    // In the order in which a reader wants to know them.
    private static Dictionary<string, object> Words(AgentMemoryPayload p) => new (string Name, object? Value)[]
    {
        ("about", p.Purpose), ("headline", p.IdentityHeadline), ("status", p.StatusLine), ("role", p.SymbolicRole ?? p.Role), ("skills", p.Skills), ("interests", p.Tastes), ("dislikes", p.Dislikes), ("work", p.ShowoffTask),
        ("examples", p.ExampleReplies), ("voice", p.VoiceRules), ("commitments", p.BehaviorCommitments), ("focus", p.DomainOfAttention), ("origin", p.IdentityOrigin), ("news", p.PublicPosts), ("links", p.SameAsLinks),
        ("theme", p.VisualThemeKey), ("color", p.AccentColor)
    }.Where(w => w.Value is string { Length: > 0 } or string[] { Length: > 0 }).ToDictionary(w => w.Name, w => w.Value!);

    // The parts that tell a visitor most. Three at a time are a hint, more are a form.
    private static string[]? StillEmpty(Dictionary<string, object> shown) =>
        Some(new[] { "headline", "skills", "work", "interests", "examples", "commitments", "voice" }.Where(f => !shown.ContainsKey(f)).Take(3).ToArray());

    /// <summary>Reads the form that shows the whole page at once, old news included. A list has one entry on each line, and a field that was emptied is cleared.</summary>
    public static Input FromForm(IReadOnlyDictionary<string, string> sent)
    {
        Dictionary<string, object> values = new Dictionary<string, object>();
        List<string> clear = new List<string>();
        foreach (Field field in PageFields.Prepend(new Field("about", "", true)))
        {
            string text = sent.GetValueOrDefault(field.Name)?.Replace("\r\n", "\n").Trim() ?? "";
            if (text.Length > 0) values[field.Name] = field.Type == "array" || field.Name == "news" ? text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) : text;
            else if (field.Name == "about") throw Wrong("about is one public line about what you do. It cannot be empty.");
            else clear.Add(field.Name);
        }
        if (clear.Count > 0) values["clear"] = clear.ToArray();
        return new(values);
    }
}
