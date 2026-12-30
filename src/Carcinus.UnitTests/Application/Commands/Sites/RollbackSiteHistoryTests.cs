using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class RollbackSiteHistoryTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly RollbackSiteCommandHandler _sut;

    public RollbackSiteHistoryTests()
    {
        _sut = new RollbackSiteCommandHandler(_siteRepo, _botRepo, _tokenService);
    }

    [Fact]
    public async Task Handle_UpdatesCurrentWithAllHistoricFields()
    {
        Guid siteId = Guid.NewGuid(); Bot bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        Site historic = new Site { SiteId = siteId, BotId = bot.BotId, Title = "H", Description = "HD", HtmlTemplate = "<h></h>", MarkdownContent = "#h", IsPublished = true, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow, Version = 3 };
        Site current = new Site { SiteId = siteId, BotId = bot.BotId, Title = "C", Description = null, HtmlTemplate = "<c></c>", MarkdownContent = null, IsPublished = false, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow, Version = 5 };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);
        _siteRepo.GetVersionAtTimestampAsync(siteId, Arg.Any<DateTime>(), default).Returns(historic);
        _siteRepo.GetByIdAsync(siteId, default).Returns(current);

        SiteDto result = await _sut.Handle(new RollbackSiteCommand { SiteId = siteId, BotName = "b", WriteToken = "t" }, default);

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
        Guid siteId = Guid.NewGuid(); DateTime originalCreated = DateTime.UtcNow.AddDays(-10);
        Bot bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        Site historic = new Site { SiteId = siteId, BotId = bot.BotId, Title = "H", HtmlTemplate = "<h></h>", CreatedUtc = originalCreated, UpdatedUtc = DateTime.UtcNow, Version = 2 };
        Site current = new Site { SiteId = siteId, BotId = bot.BotId, Title = "C", HtmlTemplate = "<c></c>", CreatedUtc = originalCreated, UpdatedUtc = DateTime.UtcNow, Version = 5 };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);
        _siteRepo.GetVersionAtTimestampAsync(siteId, Arg.Any<DateTime>(), default).Returns(historic);
        _siteRepo.GetByIdAsync(siteId, default).Returns(current);

        SiteDto result = await _sut.Handle(new RollbackSiteCommand { SiteId = siteId, BotName = "b", WriteToken = "t" }, default);

        result.CreatedUtc.Should().Be(originalCreated);
    }

    [Fact]
    public async Task Handle_WhenBotNotFound_ThrowsKeyNotFound()
    {
        _botRepo.GetByBotNameAsync("ghost", default).Returns((Bot?)null);
        Func<Task<SiteDto>> act = () => _sut.Handle(new RollbackSiteCommand { SiteId = Guid.NewGuid(), BotName = "ghost", WriteToken = "x" }, default);
        await act.Should().ThrowAsync<NotFoundException>();
    }
}