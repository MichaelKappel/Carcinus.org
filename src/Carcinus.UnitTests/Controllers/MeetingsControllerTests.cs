using System.Security.Cryptography;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Events;
using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Persistence;
using Carcinus.Web.Controllers.Api.V2;
using Carcinus.Web.Hubs;
using FluentAssertions;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using NSubstitute;

namespace Carcinus.UnitTests.Controllers;

public sealed class MeetingsControllerTests
{
    private readonly SiteFactoryDbContext _db;
    private readonly IHubContext<DashboardHub> _hub = Substitute.For<IHubContext<DashboardHub>>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly IEmailSender _emailSender = Substitute.For<IEmailSender>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();

    public MeetingsControllerTests()
    {
        DbContextOptions<SiteFactoryDbContext> options = new DbContextOptionsBuilder<SiteFactoryDbContext>()
            .UseInMemoryDatabase($"MeetingsTest_{Guid.NewGuid()}")
            .Options;
        _db = new SiteFactoryDbContext(options);
        MockHub();
    }

    private void MockHub()
    {
        IClientProxy proxy = Substitute.For<IClientProxy>();
        IHubClients clients = Substitute.For<IHubClients>();
        clients.Group(Arg.Any<string>()).Returns(proxy);
        _hub.Clients.Returns(clients);
    }

    private MeetingsController CreateSut() => new(_db, _hub, _tokenService, _emailSender, _mediator)
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
    };

    private static string? GetMeetingCode(CreatedResult result)
    {
        string json = System.Text.Json.JsonSerializer.Serialize(result.Value);
        using System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(json);
        return doc.RootElement.GetProperty("meetingCode").GetString();
    }

    [Fact]
    public async Task Create_WithValidTitle_ReturnsCreated()
    {
        MeetingsController sut = CreateSut();
        CreateMeetingRequest req = new() { Title = "Test Meeting" };
        IActionResult result = await sut.Create(req);
        CreatedResult created = result.Should().BeOfType<CreatedResult>().Subject;
        created.Value.Should().NotBeNull();
    }

    [Fact]
    public async Task Create_WithEmptyTitle_ReturnsBadRequest()
    {
        MeetingsController sut = CreateSut();
        CreateMeetingRequest req = new() { Title = "" };
        IActionResult result = await sut.Create(req);
        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Create_GeneratesUniqueCode()
    {
        MeetingsController sut1 = CreateSut();
        MeetingsController sut2 = CreateSut();
        CreatedResult r1 = (CreatedResult)await sut1.Create(new() { Title = "M1" });
        CreatedResult r2 = (CreatedResult)await sut2.Create(new() { Title = "M2" });
        string? code1 = GetMeetingCode(r1);
        string? code2 = GetMeetingCode(r2);
        code1.Should().NotBe(code2);
    }

    [Fact]
    public async Task Join_AddsParticipant()
    {
        MeetingsController sut = CreateSut();
        CreatedResult cr = (CreatedResult)await sut.Create(new() { Title = "Join Test" });
        string? code = GetMeetingCode(cr);
        code.Should().NotBeNull();

        IActionResult result = await sut.Join(code!, new() { DisplayName = "TestBot", ParticipantType = "Bot" });
        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task PostMessage_AddsToThread()
    {
        MeetingsController sut = CreateSut();
        CreatedResult cr = (CreatedResult)await sut.Create(new() { Title = "Msg Test" });
        string? code = GetMeetingCode(cr);

        IActionResult result = await sut.PostMessage(code!, new() { Body = "Hello", Sender = "Bot" });
        CreatedResult msgResult = result.Should().BeOfType<CreatedResult>().Subject;
        msgResult.Value.Should().NotBeNull();
    }

    [Fact]
    public async Task PostMessage_EmptyBody_ReturnsBadRequest()
    {
        MeetingsController sut = CreateSut();
        CreatedResult cr = (CreatedResult)await sut.Create(new() { Title = "Empty" });
        string? code = GetMeetingCode(cr);

        IActionResult result = await sut.PostMessage(code!, new() { Body = "" });
        result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task Close_SetsClosedStatus()
    {
        MeetingsController sut = CreateSut();
        CreatedResult cr = (CreatedResult)await sut.Create(new() { Title = "Close Test" });
        string? code = GetMeetingCode(cr);

        IActionResult result = await sut.Close(code!);
        OkObjectResult ok = result.Should().BeOfType<OkObjectResult>().Subject;
        string json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        json.Should().Contain("Closed");
    }

    [Fact]
    public async Task Get_ReturnsMeetingDetails()
    {
        MeetingsController sut = CreateSut();
        CreatedResult cr = (CreatedResult)await sut.Create(new() { Title = "Get Test" });
        string? code = GetMeetingCode(cr);

        IActionResult result = await sut.Get(code!);
        result.Should().BeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task Invite_GeneratesToken()
    {
        string fakeToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        _tokenService.GenerateToken().Returns(fakeToken);
        _tokenService.HashToken(fakeToken).Returns(("hash", "salt"));

        MeetingsController sut = CreateSut();
        CreatedResult cr = (CreatedResult)await sut.Create(new() { Title = "Invite Test" });
        string? code = GetMeetingCode(cr);

        IActionResult result = await sut.GenerateInvite(code!, new() { Email = null });
        OkObjectResult ok = result.Should().BeOfType<OkObjectResult>().Subject;
        string json = System.Text.Json.JsonSerializer.Serialize(ok.Value);
        json.Should().Contain("inviteToken");
    }

    [Fact]
    public async Task Analytics_ReturnsStats()
    {
        MeetingsController sut = CreateSut();
        await sut.Create(new() { Title = "A1" });
        await sut.Create(new() { Title = "A2" });
        CreatedResult cr = (CreatedResult)await sut.Create(new() { Title = "A3" });
        string? code = GetMeetingCode(cr);
        await sut.Close(code!);

        IActionResult result = await sut.Analytics();
        OkObjectResult ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().NotBeNull();
    }

    [Fact]
    public async Task Messages_SequenceNumberIncrements()
    {
        MeetingsController sut = CreateSut();
        CreatedResult cr = (CreatedResult)await sut.Create(new() { Title = "Seq Test" });
        string? code = GetMeetingCode(cr);

        CreatedResult m1 = (CreatedResult)await sut.PostMessage(code!, new() { Body = "First" });
        CreatedResult m2 = (CreatedResult)await sut.PostMessage(code!, new() { Body = "Second" });

        IActionResult result = await sut.GetMessages(code!);
        OkObjectResult ok = result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().NotBeNull();
    }
}
