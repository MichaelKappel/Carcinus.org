using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using MediatR;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class RollbackSiteHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly RollbackSiteCommandHandler _sut;

    public RollbackSiteHandlerTests()
    {
        _sut = new RollbackSiteCommandHandler(_siteRepo, _botRepo, _tokenService, Substitute.For<IMediator>());
    }

    [Fact]
    public async Task Handle_ValidRequest_RestoresHistoricState()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "test-bot", WriteTokenHash = "h", WriteTokenSalt = "s" };
        var now = DateTime.UtcNow;
        var historic = new Site
        {
            SiteId = siteId, BotId = bot.BotId, Title = "Old Title",
            Description = "Old Desc", HtmlTemplate = "<old></old>",
            MarkdownContent = "# old", IsPublished = true,
            CreatedUtc = now.AddDays(-2), UpdatedUtc = now.AddDays(-2), Version = 2
        };
        var current = new Site
        {
            SiteId = siteId, BotId = bot.BotId, Title = "Current Title",
            HtmlTemplate = "<current></current>", Version = 5,
            CreatedUtc = now.AddDays(-2), UpdatedUtc = now
        };
        _botRepo.GetByBotNameAsync("test-bot", default).Returns(bot);
        _tokenService.ValidateToken("token", "h", "s").Returns(true);
        _siteRepo.GetVersionAtTimestampAsync(siteId, Arg.Any<DateTime>(), default).Returns(historic);
        _siteRepo.GetByIdAsync(siteId, default).Returns(current);

        var command = new RollbackSiteCommand
        {
            SiteId = siteId, BotName = "test-bot",
            WriteToken = "token", RollbackTimestamp = now.AddDays(-1)
        };
        var result = await _sut.Handle(command, default);

        result.Title.Should().Be("Old Title");
        result.Description.Should().Be("Old Desc");
        result.HtmlTemplate.Should().Be("<old></old>");
        result.MarkdownContent.Should().Be("# old");
        result.IsPublished.Should().BeTrue();
        result.Version.Should().Be(6);
        await _siteRepo.Received(1).UpdateAsync(current, default);
    }

    [Fact]
    public async Task Handle_BotNotFound_Throws()
    {
        _botRepo.GetByBotNameAsync(Arg.Any<string>(), default).Returns((Bot?)null);
        var act = () => _sut.Handle(new RollbackSiteCommand
        {
            SiteId = Guid.NewGuid(), BotName = "ghost", WriteToken = "t"
        }, default);
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task Handle_InvalidToken_Throws()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("bad", "h", "s").Returns(false);
        var act = () => _sut.Handle(new RollbackSiteCommand
        {
            SiteId = Guid.NewGuid(), BotName = "b", WriteToken = "bad"
        }, default);
        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task Handle_HistoricVersionNotFound_Throws()
    {
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);
        _siteRepo.GetVersionAtTimestampAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), default).Returns((Site?)null);
        var act = () => _sut.Handle(new RollbackSiteCommand
        {
            SiteId = Guid.NewGuid(), BotName = "b", WriteToken = "t"
        }, default);
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task Handle_CurrentSiteNotFound_Throws()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);
        _siteRepo.GetVersionAtTimestampAsync(siteId, Arg.Any<DateTime>(), default)
            .Returns(new Site { SiteId = siteId });
        _siteRepo.GetByIdAsync(siteId, default).Returns((Site?)null);
        var act = () => _sut.Handle(new RollbackSiteCommand
        {
            SiteId = siteId, BotName = "b", WriteToken = "t"
        }, default);
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
}
