using Carcinus.Application.Commands.Sites;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class DeleteSiteOwnerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();
    private readonly DeleteSiteCommandHandler _sut;

    public DeleteSiteOwnerTests()
    {
        _sut = new DeleteSiteCommandHandler(_siteRepo, _botRepo, _tokenService);
    }

    [Fact]
    public async Task Handle_ValidRequest_Deletes()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot { BotId = Guid.NewGuid(), BotName = "b", WriteTokenHash = "h", WriteTokenSalt = "s" };
        Site site = new Site { SiteId = siteId, BotId = bot.BotId, Title = "D", HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow };
        _botRepo.GetByBotNameAsync("b", default).Returns(bot);
        _siteRepo.GetByIdAsync(siteId, default).Returns(site);
        _tokenService.ValidateToken("t", "h", "s").Returns(true);

        await _sut.Handle(new DeleteSiteCommand { SiteId = siteId, BotName = "b", WriteToken = "t" }, default);
        await _siteRepo.Received(1).DeleteAsync(site, default);
    }

    [Fact]
    public async Task Handle_BotNotFound_Throws()
    {
        Site site = new Site { SiteId = Guid.NewGuid(), HtmlTemplate = "<></>", CreatedUtc = DateTime.UtcNow, UpdatedUtc = DateTime.UtcNow };
        _siteRepo.GetByIdAsync(site.SiteId, default).Returns(site);
        _botRepo.GetByBotNameAsync("ghost", default).Returns((Bot?)null);

        Func<Task<bool>> act = () => _sut.Handle(new DeleteSiteCommand { SiteId = site.SiteId, BotName = "ghost", WriteToken = "t" }, default);
        await act.Should().ThrowAsync<NotFoundException>();
    }
}