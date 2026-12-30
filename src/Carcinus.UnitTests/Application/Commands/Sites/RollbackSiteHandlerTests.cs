using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using Carcinus.Application.Messaging;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class RollbackSiteHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly RollbackSiteCommandHandler _sut;

    public RollbackSiteHandlerTests()
    {
        _sut = new RollbackSiteCommandHandler(_siteRepo, _botRepo, _tokenService);
    }

    [Fact]
    public async Task Handle_ValidRequest_RestoresHistoricState()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot { BotId = Guid.NewGuid(), BotName = "test-bot", WriteTokenHash = "h", WriteTokenSalt = "s" };
        DateTime now = DateTime.UtcNow;
        Site historic = new Site
        {
            SiteId = siteId, BotId = bot.BotId, Title = "Old Title",
            Description = "Old Desc", HtmlTemplate = "<old></old>",
            MarkdownContent = "# old", IsPublished = true,
            CreatedUtc = now.AddDays(-2), UpdatedUtc = now.AddDays(-2), Version = 2
        };
        Site current = new Site
        {
            SiteId = siteId, BotId = bot.BotId, Title = "Current Title",
            HtmlTemplate = "<current></current>", Version = 5,
            CreatedUtc = now.AddDays(-2), UpdatedUtc = now
        };
        _botRepo.GetByBotNameAsync("test-bot", default).Returns(bot);
        _tokenService.ValidateToken("token", "h", "s").Returns(true);
        _siteRepo.GetVersionAtTimestampAsync(siteId, Arg.Any<DateTime>(), default).Returns(historic);
        _siteRepo.GetByIdAsync(siteId, default).Returns(current);

        RollbackSiteCommand command = new RollbackSiteCommand
        {
            SiteId = siteId, BotName = "test-bot",
            WriteToken = "token", RollbackTimestamp = now.AddDays(-1)
        };
        SiteDto result = await _sut.Handle(command, default);

        result.Title.Should().Be("Old Title");
        result.Description.Should().Be("Old Desc");
        result.HtmlTemplate.Should().Be("<old></old>");
        result.MarkdownContent.Should().Be("# old");
        result.IsPublished.Should().BeTrue();
        result.Version.Should().Be(6);
        await _siteRepo.Received(1).UpdateAsync(current, default);
    }

    private Bot Owner(string token, bool right)
    {
        Bot bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken(token, "h", "s").Returns(right);
        return bot;
    }

    private Task<SiteDto> Rollback(Guid siteId, string name, string token) => _sut.Handle(new RollbackSiteCommand { SiteId = siteId, BotName = name, WriteToken = token }, default);

    [Fact]
    public async Task Handle_CurrentSiteNotFound_Throws()
    {
        Owner("t", true);
        (await FluentActions.Awaiting(() => Rollback(Guid.NewGuid(), "b", "t")).Should().ThrowAsync<NotFoundException>()).WithMessage(ErrorCodes.SiteNotFound);
    }

    [Fact]
    public async Task Handle_BotNotFound_Throws()
    {
        Site site = new Site { SiteId = Guid.NewGuid() };
        _siteRepo.GetByIdAsync(site.SiteId, default).Returns(site);
        (await FluentActions.Awaiting(() => Rollback(site.SiteId, "ghost", "t")).Should().ThrowAsync<NotFoundException>()).WithMessage(ErrorCodes.BotNotFound);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Handle_StrangerOrWrongKey_ReadsNothingOfThePast(bool owner, bool rightKey)
    {
        Bot bot = Owner("t", rightKey);
        Site site = new Site { SiteId = Guid.NewGuid(), BotId = owner ? bot.BotId : Guid.NewGuid() };
        _siteRepo.GetByIdAsync(site.SiteId, default).Returns(site);
        await FluentActions.Awaiting(() => Rollback(site.SiteId, "b", "t")).Should().ThrowAsync<UnauthorizedException>();
        await _siteRepo.DidNotReceiveWithAnyArgs().GetVersionAtTimestampAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_HistoricVersionNotFound_Throws()
    {
        Bot bot = Owner("t", true);
        Site site = new Site { SiteId = Guid.NewGuid(), BotId = bot.BotId };
        _siteRepo.GetByIdAsync(site.SiteId, default).Returns(site);
        _siteRepo.GetVersionAtTimestampAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), default).Returns((Site?)null);
        (await FluentActions.Awaiting(() => Rollback(site.SiteId, "b", "t")).Should().ThrowAsync<NotFoundException>()).WithMessage(ErrorCodes.SiteNotFoundRollback);
    }

    // A page can have had another owner once. Its text from that time is not this owner's.
    [Fact]
    public async Task Handle_AnotherOwnerAtThatTime_IsRefused()
    {
        Bot bot = Owner("t", true);
        Site site = new Site { SiteId = Guid.NewGuid(), BotId = bot.BotId };
        _siteRepo.GetByIdAsync(site.SiteId, default).Returns(site);
        _siteRepo.GetVersionAtTimestampAsync(Arg.Any<Guid>(), Arg.Any<DateTime>(), default).Returns(new Site { SiteId = site.SiteId, BotId = Guid.NewGuid() });
        await FluentActions.Awaiting(() => Rollback(site.SiteId, "b", "t")).Should().ThrowAsync<UnauthorizedException>();
        await _siteRepo.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }
}
