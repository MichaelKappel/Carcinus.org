using Carcinus.Application.Commands.Sites;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class PublishSiteExtendedTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ISitePublisher _publisher = Substitute.For<ISitePublisher>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly PublishSiteCommandHandler _sut;

    public PublishSiteExtendedTests()
    {
        _sut = new PublishSiteCommandHandler(_siteRepo, _botRepo, _publisher, _tokenService, Substitute.For<MediatR.IMediator>());
    }

    [Fact]
    public async Task Handle_SetsIsPublishedTrue()
    {
        var siteId = Guid.NewGuid(); var bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        var site = new Site { SiteId = siteId, BotId = bot.BotId, Title = "P", HtmlTemplate = "<></>", IsPublished = false, CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _siteRepo.GetByIdAsync(siteId, default).Returns(site);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);
        _publisher.PublishAsync(site, "b", default).Returns("/path");

        await _sut.Handle(new PublishSiteCommand { SiteId = siteId, BotName = "b", WriteToken = "t" }, default);
        site.IsPublished.Should().BeTrue();
        await _siteRepo.Received(1).UpdateAsync(site, default);
    }
}