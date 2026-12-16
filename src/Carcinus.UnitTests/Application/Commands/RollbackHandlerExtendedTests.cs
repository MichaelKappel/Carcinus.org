using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class RollbackHandlerExtendedTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly RollbackSiteCommandHandler _sut;

    public RollbackHandlerExtendedTests()
    {
        _sut = new RollbackSiteCommandHandler(_siteRepo, _botRepo, _tokenService, Substitute.For<MediatR.IMediator>());
    }

    [Fact]
    public async Task Handle_UpdatesCurrentWithAllHistoricFields()
    {
        var siteId = Guid.NewGuid(); var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        var historic = new Site { SiteId = siteId, BotId = bot.BotId, Title = "H", Description = "HD", HtmlTemplate = "<h></h>", MarkdownContent = "#h", IsPublished = true, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow, Version = 3 };
        var current = new Site { SiteId = siteId, BotId = bot.BotId, Title = "C", Description = null, HtmlTemplate = "<c></c>", MarkdownContent = null, IsPublished = false, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow, Version = 5 };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);
        _siteRepo.GetVersionAtTimestampAsync(siteId, Arg.Any<DateTime>(), default).Returns(historic);
        _siteRepo.GetByIdAsync(siteId, default).Returns(current);

        var result = await _sut.Handle(new RollbackSiteCommand { SiteId = siteId, BotName = "b", WriteToken = "t" }, default);

        result.Title.Should().Be("H");
        result.Description.Should().Be("HD");
        result.MarkdownContent.Should().Be("#h");
        result.IsPublished.Should().BeTrue();
        result.Version.Should().Be(6);
        await _siteRepo.Received(1).UpdateAsync(current, default);
    }

    [Fact]
    public async Task Handle_PreservesCreatedUtc()
    {
        var siteId = Guid.NewGuid(); var originalCreated = DateTime.UtcNow.AddDays(-10);
        var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        var historic = new Site { SiteId = siteId, BotId = bot.BotId, Title = "H", HtmlTemplate = "<h></h>", CreatedUtc = originalCreated, UpdatedUtc = DateTime.UtcNow, Version = 2 };
        var current = new Site { SiteId = siteId, BotId = bot.BotId, Title = "C", HtmlTemplate = "<c></c>", CreatedUtc = originalCreated, UpdatedUtc = DateTime.UtcNow, Version = 5 };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);
        _siteRepo.GetVersionAtTimestampAsync(siteId, Arg.Any<DateTime>(), default).Returns(historic);
        _siteRepo.GetByIdAsync(siteId, default).Returns(current);

        var result = await _sut.Handle(new RollbackSiteCommand { SiteId = siteId, BotName = "b", WriteToken = "t" }, default);

        result.CreatedUtc.Should().Be(originalCreated);
    }

    [Fact]
    public async Task Handle_WhenBotNotFound_ThrowsKeyNotFound()
    {
        _botRepo.GetByBotNameAsync("ghost", default).Returns((Bot?)null);
        var act = () => _sut.Handle(new RollbackSiteCommand { SiteId = Guid.NewGuid(), BotName = "ghost", WriteToken = "x" }, default);
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }
}