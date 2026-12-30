using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class UpdateSiteWithoutFieldsTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly UpdateSiteCommandHandler _sut;

    public UpdateSiteWithoutFieldsTests()
    {
        _sut = new UpdateSiteCommandHandler(_siteRepo, _botRepo, _tokenService);
    }

    [Fact]
    public async Task Handle_NullValues_DoNotChange()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        Site site = new Site { SiteId = siteId, BotId = bot.BotId, Title = "Original", HtmlTemplate = "<o></o>", Version = 1, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);
        _siteRepo.GetByIdAsync(siteId, default).Returns(site);

        UpdateSiteCommand cmd = new UpdateSiteCommand { SiteId = siteId, BotName = "b", WriteToken = "t" };
        SiteDto result = await _sut.Handle(cmd, default);

        result.Title.Should().Be("Original");
        result.Version.Should().Be(2);
    }

    [Fact]
    public async Task Handle_AllNullFields_StillIncrementsVersion()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        Site site = new Site { SiteId = siteId, BotId = bot.BotId, Title = "X", HtmlTemplate = "<></>", Version = 3, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);
        _siteRepo.GetByIdAsync(siteId, default).Returns(site);

        UpdateSiteCommand cmd = new UpdateSiteCommand { SiteId = siteId, BotName = "b", WriteToken = "t" };
        SiteDto result = await _sut.Handle(cmd, default);

        result.Version.Should().Be(4);
    }
}