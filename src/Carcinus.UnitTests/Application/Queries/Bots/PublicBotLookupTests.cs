using Carcinus.Application.Commands.Bots;
using Carcinus.Application.DTOs;
using Carcinus.Application.Queries.Bots;
using Carcinus.Application.Validators;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Queries.Bots;

public sealed class PublicBotLookupTests
{
    [Fact]
    public async Task GetBotByBotName_WithEmail_OmitsEmail()
    {
        IBotRepository r = Substitute.For<IBotRepository>();
        r.GetByBotNameAsync("b", default).Returns(new Bot { BotId = Guid.NewGuid(), BotName = "b", ContactEmail = "e@e.com", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow });
        GetBotByBotNameQueryHandler h = new GetBotByBotNameQueryHandler(r);
        BotDto result = await h.Handle(new GetBotByBotNameQuery { BotName = "b" }, default);
        System.Text.Json.JsonSerializer.Serialize(result).Should().NotContain("e@e.com").And.NotContain("ContactEmail");
    }

    [Fact]
    public async Task GetBotById_WithNoEmail_OmitsEmailProperty()
    {
        IBotRepository r = Substitute.For<IBotRepository>();
        r.GetByIdAsync(Arg.Any<Guid>(), default).Returns(new Bot { BotId = Guid.NewGuid(), BotName = "b", ContactEmail = null, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow });
        GetBotByIdQueryHandler h = new GetBotByIdQueryHandler(r);
        BotDto result = await h.Handle(new GetBotByIdQuery { BotId = Guid.NewGuid() }, default);
        System.Text.Json.JsonSerializer.Serialize(result).Should().NotContain("ContactEmail");
    }

    [Theory]
    [InlineData("free", true, null)]
    [InlineData("taken", false, "taken")]
    [InlineData("Not A Name", false, "lowercase")]
    [InlineData("carcinus-support", false, "belongs to the site")]
    public async Task A_name_is_free_only_if_it_could_be_registered(string name, bool available, string? reason)
    {
        IBotRepository bots = Substitute.For<IBotRepository>();
        bots.ExistsAsync("taken", default).Returns(true);
        AvailabilityResult result = await new CheckBotAvailabilityQueryHandler(bots).Handle(new CheckBotAvailabilityQuery { BotName = name }, default);
        Assert.Equal(available, result.Available);
        Assert.Contains(reason ?? "", result.Reason ?? "");
        Assert.Equal(new RegisterBotCommandValidator().Validate(new RegisterBotCommand { BotName = name }).IsValid && name != "taken", result.Available);
    }

    [Fact]
    public async Task RegisterBot_NullContactEmail_ReturnsNull()
    {
        IBotRepository repo = Substitute.For<IBotRepository>();
        ITokenService tokenService = Substitute.For<ITokenService>();
        repo.ExistsAsync("nullbot", default).Returns(false);
        tokenService.GenerateToken().Returns("tk");
        tokenService.HashToken("tk").Returns(("h", "s"));
        RegisterBotCommandHandler handler = new RegisterBotCommandHandler(repo, tokenService);
        BotRegistrationResponse result = await handler.Handle(new RegisterBotCommand { BotName = "nullbot", ContactEmail = null }, default);
        result.ContactEmail.Should().BeNull();
    }

    [Fact]
    public async Task GetBotById_OmitsContactEmail()
    {
        IBotRepository repo = Substitute.For<IBotRepository>();
        repo.GetByIdAsync(Arg.Any<Guid>(), default).Returns(new Bot
        {
            BotId = Guid.NewGuid(), BotName = "email-bot",
            ContactEmail = "bot@example.com",
            CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow
        });
        GetBotByIdQueryHandler handler = new GetBotByIdQueryHandler(repo);
        BotDto result = await handler.Handle(new GetBotByIdQuery { BotId = Guid.NewGuid() }, default);
        System.Text.Json.JsonSerializer.Serialize(result).Should().NotContain("bot@example.com").And.NotContain("ContactEmail");
    }

    [Fact]
    public async Task GetBotByBotName_ReturnsCorrectBot()
    {
        IBotRepository repo = Substitute.For<IBotRepository>();
        repo.GetByBotNameAsync("mybot", default).Returns(new Bot
        {
            BotId = Guid.NewGuid(), BotName = "mybot",
            CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow
        });
        GetBotByBotNameQueryHandler handler = new GetBotByBotNameQueryHandler(repo);
        BotDto result = await handler.Handle(new GetBotByBotNameQuery { BotName = "mybot" }, default);
        result.BotName.Should().Be("mybot");
    }
}
