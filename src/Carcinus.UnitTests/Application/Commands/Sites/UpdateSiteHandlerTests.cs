using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using Carcinus.Application.Messaging;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class UpdateSiteHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    private UpdateSiteCommandHandler CreateSut()
        => new(_siteRepo, _botRepo, _tokenService);

    [Fact]
    public async Task Handle_WhenUpdatingAllFields_ShouldUpdateAndIncrementVersion()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        Site site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "Old Title",
            Description = "Old Desc",
            HtmlTemplate = "<html>Old</html>",
            MarkdownContent = "# Old",
            IsPublished = false,
            Version = 3,
            CreatedUtc = DateTime.UtcNow.AddDays(-1),
            UpdatedUtc = DateTime.UtcNow.AddDays(-1)
        };
        UpdateSiteCommand command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            Title = "New Title",
            Description = "New Desc",
            HtmlTemplate = "<html>New</html>",
            MarkdownContent = "# New",
            IsPublished = true
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        UpdateSiteCommandHandler sut = CreateSut();
        SiteDto result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("New Title");
        result.Description.Should().Be("New Desc");
        result.HtmlTemplate.Should().Be("<html>New</html>");
        result.MarkdownContent.Should().Be("# New");
        result.IsPublished.Should().BeTrue();
        result.Version.Should().Be(4);
        result.UpdatedUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(1));
        await _siteRepo.Received(1).UpdateAsync(site, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSiteNotFound_ShouldThrowKeyNotFoundException()
    {
        Guid siteId = Guid.NewGuid();
        UpdateSiteCommand command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns((Site?)null);

        UpdateSiteCommandHandler sut = CreateSut();
        Func<Task<SiteDto>> act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .WithMessage(ErrorCodes.SiteNotFound);
    }

    [Fact]
    public async Task Handle_WhenBotNotFound_ShouldThrowKeyNotFoundException()
    {
        Guid siteId = Guid.NewGuid();
        Site site = new Site
        {
            SiteId = siteId,
            BotId = Guid.NewGuid(),
            Title = "Title",
            HtmlTemplate = "<html></html>"
        };
        UpdateSiteCommand command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "nonexistent-bot",
            WriteToken = "token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("nonexistent-bot", Arg.Any<CancellationToken>()).Returns((Bot?)null);

        UpdateSiteCommandHandler sut = CreateSut();
        Func<Task<SiteDto>> act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>()
            .WithMessage(ErrorCodes.BotNotFound);
    }

    [Fact]
    public async Task Handle_WhenTokenIsInvalid_ShouldThrowUnauthorizedAccessException()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        Site site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "Title",
            HtmlTemplate = "<html></html>"
        };
        UpdateSiteCommand command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "invalid-token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("invalid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(false);

        UpdateSiteCommandHandler sut = CreateSut();
        Func<Task<SiteDto>> act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedException>()
            .WithMessage(ErrorCodes.InvalidWriteToken);
    }

    [Fact]
    public async Task Handle_WhenUpdatingTitleOnly_ShouldOnlyChangeTitle()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        Site site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "Old Title",
            Description = "Old Desc",
            HtmlTemplate = "<html>Old</html>",
            MarkdownContent = "# Old",
            IsPublished = false,
            Version = 1,
            CreatedUtc = DateTime.UtcNow.AddDays(-1)
        };
        UpdateSiteCommand command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            Title = "New Title Only"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        UpdateSiteCommandHandler sut = CreateSut();
        SiteDto result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("New Title Only");
        result.Description.Should().Be("Old Desc");
        result.HtmlTemplate.Should().Be("<html>Old</html>");
        result.MarkdownContent.Should().Be("# Old");
        result.IsPublished.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenUpdatingDescriptionOnly_ShouldOnlyChangeDescription()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        Site site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "Old Title",
            Description = "Old Desc",
            HtmlTemplate = "<html>Old</html>",
            MarkdownContent = "# Old",
            IsPublished = false,
            Version = 1
        };
        UpdateSiteCommand command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            Description = "New Description"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        UpdateSiteCommandHandler sut = CreateSut();
        SiteDto result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("Old Title");
        result.Description.Should().Be("New Description");
        result.HtmlTemplate.Should().Be("<html>Old</html>");
        result.MarkdownContent.Should().Be("# Old");
        result.IsPublished.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenUpdatingHtmlTemplateOnly_ShouldOnlyChangeHtmlTemplate()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        Site site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "Old Title",
            Description = "Old Desc",
            HtmlTemplate = "<html>Old</html>",
            MarkdownContent = "# Old",
            IsPublished = false,
            Version = 1
        };
        UpdateSiteCommand command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            HtmlTemplate = "<html>NewTemplate</html>"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        UpdateSiteCommandHandler sut = CreateSut();
        SiteDto result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("Old Title");
        result.Description.Should().Be("Old Desc");
        result.HtmlTemplate.Should().Be("<html>NewTemplate</html>");
        result.MarkdownContent.Should().Be("# Old");
        result.IsPublished.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenUpdatingMarkdownOnly_ShouldOnlyChangeMarkdown()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        Site site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "Old Title",
            Description = "Old Desc",
            HtmlTemplate = "<html>Old</html>",
            MarkdownContent = "# Old",
            IsPublished = false,
            Version = 1
        };
        UpdateSiteCommand command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            MarkdownContent = "# New Markdown"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        UpdateSiteCommandHandler sut = CreateSut();
        SiteDto result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("Old Title");
        result.Description.Should().Be("Old Desc");
        result.HtmlTemplate.Should().Be("<html>Old</html>");
        result.MarkdownContent.Should().Be("# New Markdown");
        result.IsPublished.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenUpdatingIsPublishedOnly_ShouldOnlyChangeIsPublished()
    {
        Guid siteId = Guid.NewGuid();
        Bot bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        Site site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "Old Title",
            Description = "Old Desc",
            HtmlTemplate = "<html>Old</html>",
            MarkdownContent = "# Old",
            IsPublished = false,
            Version = 1
        };
        UpdateSiteCommand command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            IsPublished = true
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        UpdateSiteCommandHandler sut = CreateSut();
        SiteDto result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("Old Title");
        result.Description.Should().Be("Old Desc");
        result.HtmlTemplate.Should().Be("<html>Old</html>");
        result.MarkdownContent.Should().Be("# Old");
        result.IsPublished.Should().BeTrue();
    }
}
