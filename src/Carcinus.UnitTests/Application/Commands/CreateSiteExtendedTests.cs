using Carcinus.Application.Commands.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class CreateSiteExtendedTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly CreateSiteCommandHandler _sut;

    public CreateSiteExtendedTests()
    {
        _sut = new CreateSiteCommandHandler(_siteRepo, _botRepo, _tokenService, Substitute.For<MediatR.IMediator>());
    }

    [Fact]
    public async Task Handle_WithAllFields_CreatesSite()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);

        var cmd = new CreateSiteCommand { BotName = "b", Title = "T", Description = "D", HtmlTemplate = "<html></html>", MarkdownContent = "# md", WriteToken = "t" };
        var result = await _sut.Handle(cmd, default);

        result.Title.Should().Be("T");
        result.Description.Should().Be("D");
        result.MarkdownContent.Should().Be("# md");
        result.IsPublished.Should().BeFalse();
        result.Version.Should().Be(1);
    }

    [Fact]
    public async Task Handle_NullDescAndMarkdown_Works()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);

        var cmd = new CreateSiteCommand { BotName = "b", Title = "T", HtmlTemplate = "<html></html>", WriteToken = "t" };
        var result = await _sut.Handle(cmd, default);

        result.Description.Should().BeNull();
        result.MarkdownContent.Should().BeNull();
    }

    [Fact]
    public async Task Handle_GeneratesNewGuid()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);

        var cmd = new CreateSiteCommand { BotName = "b", Title = "T", HtmlTemplate = "<html></html>", WriteToken = "t" };
        var result = await _sut.Handle(cmd, default);

        result.SiteId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task Handle_AddsToRepository()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);

        var cmd = new CreateSiteCommand { BotName = "b", Title = "T", HtmlTemplate = "<html></html>", WriteToken = "t" };
        await _sut.Handle(cmd, default);

        await _siteRepo.Received(1).AddAsync(Arg.Is<Site>(s => s.Title == "T" && s.BotId == bot.BotId), default);
    }
}