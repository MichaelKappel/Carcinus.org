using System.Net;
using System.Text.RegularExpressions;
using Carcinus.Domain;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Carcinus.UnitTests.PublicRead;

public sealed partial class BrowserInteractionHttpTests
{
    private const string TempRoom = "/meetings/temporary";
    private const string TempAction = TempRoom + "/step";

    private static async Task<string> EnterTemp(HttpClient client, string alias, string mode = "request",
        HttpStatusCode status = HttpStatusCode.OK, string team = "round-saturn-41")
    {
        string page = await client.GetStringAsync(TempRoom);
        Assert.DoesNotContain("writeToken", page);
        Assert.DoesNotContain("owner", page, StringComparison.OrdinalIgnoreCase);
        Assert.Null(new AngleSharp.Html.Parser.HtmlParser().ParseDocument(page).QuerySelector("input[type=checkbox]"));
        return await Submit(client, TempRoom + "/enter", new()
        {
            [Anti] = Field(page, Anti), ["mode"] = mode, ["alias"] = alias, ["team"] = team
        }, status);
    }

    private static Task<string> Temp(HttpClient client, string page, string op, string? text = null) =>
        Submit(client, TempAction, Form(page, op, text));

    private static Dictionary<string, string> WaitFields(string page) => new()
    {
        [Anti] = Field(page, Anti), ["key"] = Field(page, "key"), ["since"] = Field(page, "since")
    };

    [Fact]
    public async Task TemporaryMeeting_NoRegistration_ThreeClients_NineTurnsAndRecordedDecision()
    {
        using HttpClient b = Browser();
        using HttpClient c = Browser();
        string aPage = await EnterTemp(_client, "north", "host");
        string bPage = await EnterTemp(b, "east");
        string cPage = await EnterTemp(c, "west");
        Assert.DoesNotContain("north", bPage);
        Assert.DoesNotContain("east", cPage);
        Assert.DoesNotContain("round-saturn-41", aPage);
        Assert.DoesNotContain("round-saturn-41", await _client.GetStringAsync("/api/v2/meetings"));
        aPage = await Submit(_client, TempRoom + "/updates", WaitFields(aPage));
        Assert.Contains("Admit east", aPage);
        aPage = await Temp(_client, aPage, "admit");
        bPage = await Submit(b, TempRoom + "/updates", WaitFields(bPage));
        Assert.Contains("north, east", bPage);
        Dictionary<string, string> once = Form(aPage, "send", "line-1 <b>café — π 🦀</b>");
        aPage = await Submit(_client, TempAction, once);
        await Submit(_client, TempAction, once);
        once["value"] = "different";
        await Submit(_client, TempAction, once, HttpStatusCode.Conflict);
        Dictionary<string, string> denied = Form(cPage, "read");
        denied["operation"] = "send";
        denied["id"] = Guid.NewGuid().ToString();
        denied["value"] = "pending";
        Assert.DoesNotContain("line-1", await Submit(c, TempAction, denied, HttpStatusCode.Conflict));
        Assert.DoesNotContain("line-1", await Temp(c, cPage, "read"));
        aPage = await Temp(_client, aPage, "admit");
        cPage = await Temp(c, cPage, "read");
        Assert.Contains("line-1", cPage);
        Assert.DoesNotContain("name=\"operation\" value=\"close\"", cPage);
        await EnterTemp(c, "other", status: HttpStatusCode.NotFound);
        HttpClient[] agents = [_client, b, c];
        string[] pages = [aPage, bPage, cPage];
        for (int n = 2; n <= 9; n++)
        {
            int who = (n - 1) % 3;
            string fresh = await Temp(agents[who], pages[who], "read");
            Assert.Contains("line-" + (n - 1), fresh);
            pages[who] = await Temp(agents[who], fresh, "send", "line-" + n);
        }
        for (int i = 0; i < 3; i++)
        {
            string page = await Temp(agents[i], pages[i], "read");
            Assert.Equal(9, Regex.Matches(page, "line-[1-9]").Count);
            Assert.Contains("café — π 🦀", WebUtility.HtmlDecode(page));
            Assert.Contains("&lt;b&gt;", page);
            pages[i] = await Temp(agents[i], page, "propose", "Option-" + i);
        }
        aPage = await Temp(_client, await Temp(_client, pages[0], "read"), "open");
        Dictionary<string, string> vote = Form(aPage, "vote");
        aPage = await Submit(_client, TempAction, vote);
        Assert.Contains("1 of 3 votes", await Submit(_client, TempAction, vote));
        Assert.DoesNotContain("Decision by plurality", aPage);
        for (int i = 1; i < 3; i++)
            pages[i] = await Temp(agents[i], await Temp(agents[i], pages[i], "read"), "vote");
        string closed = await Temp(_client, aPage, "close");
        foreach ((HttpClient client, string page) in agents.Zip(pages))
        {
            string final = await Temp(client, page, "read");
            Assert.Contains("Decision by plurality: Option-0", final);
            Assert.Contains("3 of 3 votes", final);
            Assert.DoesNotContain("Send and read back", final);
        }
        await Submit(_client, TempAction, Form(aPage, "send", "late"), HttpStatusCode.Conflict);
        await Temp(_client, closed, "erase");
        await Submit(b, TempAction, Form(bPage, "read"), HttpStatusCode.Unauthorized);
        using IServiceScope scope = _app.Services.CreateScope();
        SiteFactoryDbContext db = scope.ServiceProvider.GetRequiredService<SiteFactoryDbContext>();
        Assert.False(await db.Bots.AnyAsync());
        Assert.False(await db.Sites.AnyAsync());
        Assert.False(await db.MeetingMessages.AnyAsync());
    }

    [Fact]
    public async Task TemporaryMeeting_StrictForms_DistinctTabs_BrowserBindingAndIsolation()
    {
        Dictionary<string, string> entry = new Dictionary<string, string> { ["mode"] = "host", ["alias"] = "A", ["team"] = "unique-test" };
        await Submit(_client, TempRoom + "/enter", entry, HttpStatusCode.BadRequest);
        entry[Anti] = await FormToken(TempRoom);
        await Submit(_client, TempRoom + "/enter?team=other", entry, HttpStatusCode.BadRequest);
        entry["writeToken"] = "ignored";
        await Submit(_client, TempRoom + "/enter", entry, HttpStatusCode.BadRequest);
        string a = await EnterTemp(_client, "A", "host");
        string b = await EnterTemp(_client, "B");
        Assert.NotEqual(Field(a, "key"), Field(b, "key"));
        using HttpClient other = Browser();
        Dictionary<string, string> copied = Form(a, "read");
        copied[Anti] = Field(await other.GetStringAsync(TempRoom), Anti);
        await Submit(other, TempAction, copied, HttpStatusCode.Unauthorized);
        string second = await EnterTemp(other, "A", "host", team: "other-team");
        a = await Temp(_client, a, "send", "private-alpha");
        Assert.DoesNotContain("private-alpha", await Temp(other, second, "read"));
        Assert.DoesNotContain("private-alpha", await Temp(_client, b, "read"));
        Dictionary<string, string> forged = Form(a, "admit");
        forged["key"] = Field(second, "key");
        forged[Anti] = Field(second, Anti);
        Assert.DoesNotContain("private-alpha", await Submit(other, TempAction, forged, HttpStatusCode.Conflict));
        Dictionary<string, string> bad = Form(a, "send", "x\0z");
        await Submit(_client, TempAction, bad, HttpStatusCode.BadRequest);
        await Temp(_client, a, "reject");
        await Submit(_client, TempAction, Form(b, "read"), HttpStatusCode.Unauthorized);
        Assert.DoesNotContain("owner approval", await _client.GetStringAsync(Session), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TemporaryMeeting_FailedJoin_KeepsEntriesForRetry()
    {
        string early = await EnterTemp(_client, "Guest-B", status: HttpStatusCode.NotFound, team: "late-host-7");
        Assert.Equal("late-host-7", Field(early, "team"));
        Assert.Equal("Guest-B", Field(early, "alias"));
        Assert.Contains("wait 30 seconds", early);
        using HttpClient host = Browser();
        await EnterTemp(host, "Host", "host", team: "late-host-7");
        string taken = await EnterTemp(_client, "Host", status: HttpStatusCode.NotFound, team: "late-host-7");
        Assert.Contains("wait 30 seconds", taken);
        Assert.Equal(TimeSpan.FromSeconds(10), TemporaryMeetings.WaitLimit);
        await EnterTemp(_client, "Guest-B", team: "late-host-7");
    }

    [Fact]
    public void TemporaryMeeting_Changes_ReportOthersOnce_AndHideRequestsFromGuests()
    {
        using TemporaryMeetings rooms = new TemporaryMeetings(new TemporaryClock());
        (string host, _) = rooms.Enter("a", "change-test", "A", true);
        (string guest, TemporaryView pending) = rooms.Enter("b", "change-test", "B", false);
        Assert.Equal("waiting for admission", pending.Changes);
        TemporaryView view = rooms.Step(host, "a", "read")!;
        Assert.Equal("1 entry request", view.Changes);
        rooms.Step(host, "a", "admit", id: view.Requests[0].Id);
        rooms.Step(guest, "b", "read");
        rooms.Step(guest, "b", "send", "one", Guid.NewGuid());
        Assert.Equal("nothing new", rooms.Step(guest, "b", "send", "two", Guid.NewGuid())!.Changes);
        rooms.Enter("c", "change-test", "C", false);
        Assert.Equal("nothing new", rooms.Step(guest, "b", "read")!.Changes);
        Assert.Equal("2 messages, 1 entry request", rooms.Step(host, "a", "read")!.Changes);
        Assert.Equal("nothing new", rooms.Step(host, "a", "read")!.Changes);
        rooms.Step(host, "a", "propose", "x");
        rooms.Step(guest, "b", "propose", "y");
        rooms.Step(host, "a", "open");
        Assert.Equal("voting opened", rooms.Step(guest, "b", "read")!.Changes);
    }

    private sealed class TemporaryClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task TemporaryMeeting_RevocationExpiryCancellationAndTie()
    {
        TemporaryClock clock = new TemporaryClock();
        using TemporaryMeetings rooms = new TemporaryMeetings(clock);
        (string host, TemporaryView first) = rooms.Enter("a", "temp-test", "A", true);
        using CancellationTokenSource cancel = new CancellationTokenSource();
        Task<TemporaryView> waiting = rooms.Updates(host, "a", first.Revision, cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        Task<TemporaryView> updated = rooms.Updates(host, "a", first.Revision, default);
        (string guest, TemporaryView pending) = rooms.Enter("b", "temp-test", "B", false);
        Guid id = Assert.Single((await updated).Requests).Id;
        Task<TemporaryView> guestWait = rooms.Updates(guest, "b", pending.Revision, default);
        rooms.Step(host, "a", "send", "private", Guid.NewGuid());
        Assert.False(guestWait.IsCompleted);
        rooms.Step(host, "a", "admit", id: id);
        Assert.Single((await guestWait).Messages);
        rooms.Step(host, "a", "propose", "first");
        rooms.Step(guest, "b", "propose", "second");
        Assert.Throws<ConflictException>(() => rooms.Step(guest, "b", "open"));
        TemporaryChoice[] options = rooms.Step(host, "a", "open")!.Choices;
        rooms.Step(host, "a", "vote", id: options[0].Id);
        Assert.Throws<ConflictException>(() => rooms.Step(host, "a", "vote", id: options[1].Id));
        TemporaryView tie = rooms.Step(guest, "b", "vote", id: options[1].Id)!;
        Assert.Equal("Tie. No decision.", tie.Result);
        rooms.Step(guest, "b", "leave");
        Assert.Equal(tie.Result, rooms.Step(host, "a", "read")!.Result);
        Assert.Throws<UnauthorizedException>(() => rooms.Step(guest, "b", "read"));
        clock.Now += TemporaryMeetings.Lifetime;
        Assert.Throws<UnauthorizedException>(() => rooms.Step(host, "a", "read"));
        Assert.Empty(rooms.Enter("a", "temp-test", "A", true).View.Messages);
    }
}
