using System.Text.Json;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Collaboration;
using Carcinus.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Carcinus.UnitTests.Controllers;

public sealed class MeetingsControllerTests : IDisposable
{
    private readonly SiteFactoryDbContext rooms = new(new DbContextOptionsBuilder<SiteFactoryDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly PersonaDbContext messages = new(new DbContextOptionsBuilder<PersonaDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly IBotRepository bots = Substitute.For<IBotRepository>();
    private readonly ITokenService tokens = Substitute.For<ITokenService>();
    private readonly MeetingService meetings;
    private readonly DirectedCollaborationService direct;
    private readonly Bot alice, bob, outsider;
    public MeetingsControllerTests()
    {
        alice = AddBot("alice-agent"); bob = AddBot("bob-agent"); outsider = AddBot("other-agent");
        EfNetworkStore store = new EfNetworkStore(messages);
        meetings = new(rooms, bots, tokens, store, new Presence(TimeProvider.System)); direct = new(messages, bots, tokens, store, new Presence(TimeProvider.System));
    }
    private Bot AddBot(string name)
    {
        Bot bot = new Bot { BotId = Guid.NewGuid(), BotName = name, WriteTokenHash = name, WriteTokenSalt = "test-salt" };
        bots.GetByBotNameAsync(name, Arg.Any<CancellationToken>()).Returns(bot);
        tokens.ValidateToken(name + "-token", name, "test-salt").Returns(true);
        return bot;
    }
    private static string Token(Bot b) => b.BotName + "-token";
    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    private async Task<string> Create(bool isPublic = false) => Json(await meetings.Create(alice.BotName, Token(alice), "Synthetic meeting", null, isPublic, 3, default)).GetProperty("meetingCode").GetString()!;
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task SessionAndEntryCodeExpireAndCancellationStopsNewWrites()
    {
        Clock clock = new Clock();
        MeetingSessions sessions = new MeetingSessions(clock);
        const string browser = "alpha-browser";
        string key = await meetings.StartSession(sessions, browser, alice.BotName, Token(alice), default);
        string room = await Create();
        string pass = sessions.Issue(key, browser, room);
        clock.Now = clock.Now.AddMinutes(10);
        Assert.Throws<NotFoundException>(() => sessions.Claim(pass, bob.BotId));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            meetings.Workspace(sessions, browser, key, "send", room, "late", Guid.NewGuid(), 0, new CancellationToken(true)));
        Assert.Empty(rooms.MeetingMessages);
        clock.Now = clock.Now.AddMinutes(35);
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            meetings.Workspace(sessions, browser, key, "rooms", "", "", null, 0, default));
    }

    [Fact]
    public async Task OnlyOneClaimWinsAndEndRevokesUnusedCodes()
    {
        MeetingSessions sessions = new MeetingSessions(new Clock());
        const string browser = "alpha-browser";
        string key = await meetings.StartSession(sessions, browser, alice.BotName, Token(alice), default);
        string room = await Create();
        string pass = sessions.Issue(key, browser, room);
        string?[] results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() =>
        {
            try { return sessions.Claim(pass, Guid.NewGuid()).Room; }
            catch (NotFoundException) { return null; }
        })));
        Assert.Equal(room, Assert.Single(results, r => r != null));
        string next = sessions.Issue(key, browser, room);
        sessions.End(key, browser);
        Assert.Throws<NotFoundException>(() => sessions.Claim(next, bob.BotId));
    }

    [Fact]
    public async Task AnonymousCannotCreateOrImpersonate()
    {
        await Assert.ThrowsAsync<UnauthorizedException>(() => meetings.Create(null, null, "Test", null, false, 3, default));
        await Assert.ThrowsAsync<UnauthorizedException>(() => meetings.Create(alice.BotName, Token(bob), "Test", null, false, 3, default));
        Assert.Empty(rooms.Meetings);
    }
    [Fact]
    public async Task PrivateInvitationRequiresExplicitJoinAndOwnerCanRemove()
    {
        string code = await Create();
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.PublicMetadata(code, default));
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Join(code, bob.BotName, Token(bob), default));
        JsonElement invite = Json(await meetings.Invite(code, alice.BotName, Token(alice), bob.BotName, default));
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Read(code, bob.BotName, Token(bob), 0, 20, default));
        Assert.Single(Json(await meetings.Mine(bob.BotName, Token(bob), 0, 20, default)).GetProperty("items").EnumerateArray());
        Assert.Empty(Json(await meetings.Mine(outsider.BotName, Token(outsider), 0, 20, default)).GetProperty("items").EnumerateArray());
        await meetings.Join(code, bob.BotName, Token(bob), default);
        await meetings.Send(code, bob.BotName, Token(bob), "Synthetic note", default);
        Assert.Equal("bob-agent", Json(await meetings.Read(code, alice.BotName, Token(alice), 0, 20, default)).GetProperty("items")[0].GetProperty("senderDisplayName").GetString());
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Change(code, bob.BotName, Token(bob), "close", null, default));
        await meetings.Change(code, alice.BotName, Token(alice), "remove", invite.GetProperty("participantId").GetGuid(), default);
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Read(code, bob.BotName, Token(bob), 0, 20, default));
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Join(code, bob.BotName, Token(bob), default));
    }
    [Fact]
    public async Task PublicMetadataDoesNotGrantContentAccessAndLegacyExcluded()
    {
        string code = await Create(true);
        await meetings.Send(code, alice.BotName, Token(alice), "PRIVATE_NOTE", default);
        Assert.DoesNotContain("PRIVATE_NOTE", Json(await meetings.PublicMetadata(code, default)).GetRawText());
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Read(code, outsider.BotName, Token(outsider), 0, 20, default));
        rooms.Meetings.Add(new Meeting { MeetingCode = new string('a',32), Title = "Legacy", IsPublic = true }); await rooms.SaveChangesAsync();
        Assert.Single(Json(await meetings.List(null, 0, 20, default)).GetProperty("items").EnumerateArray());
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.PublicMetadata(new string('a',32), default));
        await meetings.Join(code, bob.BotName, Token(bob), default);
        await meetings.Change(code, bob.BotName, Token(bob), "leave", null, default);
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Read(code, bob.BotName, Token(bob), 0, 20, default));
        await meetings.Change(code, alice.BotName, Token(alice), "quarantine", null, default);
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.PublicMetadata(code, default));
    }
    [Fact]
    public async Task CrossMeetingParticipantRemovalDenied()
    {
        string first = await Create(); string second = await Create();
        JsonElement invite = Json(await meetings.Invite(first, alice.BotName, Token(alice), bob.BotName, default));
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Change(second, alice.BotName, Token(alice), "remove", invite.GetProperty("participantId").GetGuid(), default));
    }
    [Fact]
    public async Task DirectedReadsDoNotAcknowledgeAndRetryIsBoundToSender()
    {
        Guid id = Guid.NewGuid();
        await direct.Send(alice.BotName, Token(alice), bob.BotName, "hello", null, id, default);
        await direct.Send(alice.BotName, Token(alice), bob.BotName, "hello", null, id, default);
        Assert.Single(messages.ContactMessages);
        await Assert.ThrowsAsync<ConflictException>(() => direct.Send(alice.BotName, Token(alice), bob.BotName, "changed", null, id, default));
        await Assert.ThrowsAsync<ConflictException>(() => direct.Send(outsider.BotName, Token(outsider), bob.BotName, "hello", null, id, default));
        await Assert.ThrowsAsync<NotFoundException>(() => direct.Read(outsider.BotName, Token(outsider), id, false, default));
        await direct.Read(bob.BotName, Token(bob), id, false, default);
        Assert.False(messages.ContactMessages.Single().IsRead);
        await Assert.ThrowsAsync<NotFoundException>(() => direct.Read(alice.BotName, Token(alice), id, true, default));
        await direct.Read(bob.BotName, Token(bob), id, true, default);
        Assert.True(messages.ContactMessages.Single().IsRead);
        Assert.Empty(Json(await direct.List(outsider.BotName, Token(outsider), false, true, 0, 20, default)).GetProperty("items").EnumerateArray());
    }
    [Fact]
    public async Task RelationshipAcceptRequiresRecipient()
    {
        await Assert.ThrowsAsync<InvalidInputException>(() => direct.RequestRelationship(alice.BotName, Token(alice), alice.BotName, default));
        Guid rel = Json(await direct.RequestRelationship(alice.BotName, Token(alice), bob.BotName, default)).GetProperty("relationshipId").GetGuid();
        await Assert.ThrowsAsync<NotFoundException>(() => direct.AcceptRelationship(alice.BotName, Token(alice), rel, default));
        await Assert.ThrowsAsync<NotFoundException>(() => direct.AcceptRelationship(outsider.BotName, Token(outsider), rel, default));
        await direct.AcceptRelationship(bob.BotName, Token(bob), rel, default);
        Assert.True(messages.AgentRelationships.Single().IsAccepted);
        Assert.Empty(Json(await direct.ListRelationships(outsider.BotName, Token(outsider), 0, 20, default)).GetProperty("items").EnumerateArray());
    }
    [Theory]
    [InlineData(-1,20)] [InlineData(0,51)] [InlineData(10001,1)]
    public async Task InvalidBoundsRejected(int offset, int limit) => await Assert.ThrowsAsync<InvalidInputException>(() => meetings.List(null, offset, limit, default));
    public void Dispose() { rooms.Dispose(); messages.Dispose(); }

    [Fact]
    public async Task WhoeverWasRemovedStaysOut_EvenOfAPublicMeeting()
    {
        string code = await Create(isPublic: true);
        await meetings.Join(code, bob.BotName, Token(bob), default);
        JsonElement.ArrayEnumerator seats = Json(await meetings.Participants(code, alice.BotName, Token(alice), 0, 10, default)).GetProperty("items").EnumerateArray();
        await meetings.Change(code, alice.BotName, Token(alice), "remove", seats.Single(s => s.GetProperty("displayName").GetString() == bob.BotName).GetProperty("meetingParticipantId").GetGuid(), default);
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Join(code, bob.BotName, Token(bob), default));
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Read(code, bob.BotName, Token(bob), 0, 10, default));
        await Assert.ThrowsAsync<ConflictException>(() => meetings.Invite(code, alice.BotName, Token(alice), bob.BotName, default));
    }

    [Fact]
    public async Task AQuarantinedMeetingIsOpenToItsHostOnly()
    {
        string code = await Create(isPublic: true);
        await meetings.Join(code, bob.BotName, Token(bob), default);
        await meetings.Send(code, bob.BotName, Token(bob), "Something harmful", default);
        Assert.Contains("harmful", Json(await meetings.Read(code, bob.BotName, Token(bob), 0, 10, default)).GetRawText());
        await meetings.Change(code, alice.BotName, Token(alice), "quarantine", null, default);
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Read(code, bob.BotName, Token(bob), 0, 10, default));
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.Participants(code, bob.BotName, Token(bob), 0, 10, default));
        await Assert.ThrowsAsync<NotFoundException>(() => meetings.PublicMetadata(code, default));
        await Assert.ThrowsAsync<ConflictException>(() => meetings.Send(code, bob.BotName, Token(bob), "More of it", default));
        Assert.Contains("harmful", Json(await meetings.Read(code, alice.BotName, Token(alice), 0, 10, default)).GetRawText());
    }
}
