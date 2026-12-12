using Carcinus.Application.Commands.Sites;
using Carcinus.Application.DTOs;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;
using FluentAssertions;
using NSubstitute;
using MediatR;

namespace Carcinus.UnitTests.Application.Commands.Sites;

public sealed class UpdateSiteHandlerTests
{
    private readonly ISiteRepository _siteRepo = Substitute.For<ISiteRepository>();
    private readonly IBotRepository _botRepo = Substitute.For<IBotRepository>();
    private readonly ITokenService _tokenService = Substitute.For<ITokenService>();

    private UpdateSiteCommandHandler CreateSut()
        => new(_siteRepo, _botRepo, _tokenService, Substitute.For<IMediator>());

    [Fact]
    public async Task Handle_WhenUpdatingAllFields_ShouldUpdateAndIncrementVersion()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var site = new Site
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
        var command = new UpdateSiteCommand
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

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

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
        var siteId = Guid.NewGuid();
        var command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns((Site?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.SiteNotFound);
    }

    [Fact]
    public async Task Handle_WhenBotNotFound_ShouldThrowKeyNotFoundException()
    {
        var siteId = Guid.NewGuid();
        var site = new Site
        {
            SiteId = siteId,
            BotId = Guid.NewGuid(),
            Title = "Title",
            HtmlTemplate = "<html></html>"
        };
        var command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "nonexistent-bot",
            WriteToken = "token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("nonexistent-bot", Arg.Any<CancellationToken>()).Returns((Bot?)null);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>()
            .WithMessage(ErrorCodes.BotNotFound);
    }

    [Fact]
    public async Task Handle_WhenTokenIsInvalid_ShouldThrowUnauthorizedAccessException()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var site = new Site
        {
            SiteId = siteId,
            BotId = bot.BotId,
            Title = "Title",
            HtmlTemplate = "<html></html>"
        };
        var command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "invalid-token"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("invalid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(false);

        var sut = CreateSut();
        var act = () => sut.Handle(command, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedAccessException>()
            .WithMessage(ErrorCodes.InvalidWriteToken);
    }

    [Fact]
    public async Task Handle_WhenUpdatingTitleOnly_ShouldOnlyChangeTitle()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var site = new Site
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
        var command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            Title = "New Title Only"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("New Title Only");
        result.Description.Should().Be("Old Desc");
        result.HtmlTemplate.Should().Be("<html>Old</html>");
        result.MarkdownContent.Should().Be("# Old");
        result.IsPublished.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenUpdatingDescriptionOnly_ShouldOnlyChangeDescription()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var site = new Site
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
        var command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            Description = "New Description"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("Old Title");
        result.Description.Should().Be("New Description");
        result.HtmlTemplate.Should().Be("<html>Old</html>");
        result.MarkdownContent.Should().Be("# Old");
        result.IsPublished.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenUpdatingHtmlTemplateOnly_ShouldOnlyChangeHtmlTemplate()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var site = new Site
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
        var command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            HtmlTemplate = "<html>NewTemplate</html>"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("Old Title");
        result.Description.Should().Be("Old Desc");
        result.HtmlTemplate.Should().Be("<html>NewTemplate</html>");
        result.MarkdownContent.Should().Be("# Old");
        result.IsPublished.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenUpdatingMarkdownOnly_ShouldOnlyChangeMarkdown()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var site = new Site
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
        var command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            MarkdownContent = "# New Markdown"
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("Old Title");
        result.Description.Should().Be("Old Desc");
        result.HtmlTemplate.Should().Be("<html>Old</html>");
        result.MarkdownContent.Should().Be("# New Markdown");
        result.IsPublished.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenUpdatingIsPublishedOnly_ShouldOnlyChangeIsPublished()
    {
        var siteId = Guid.NewGuid();
        var bot = new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = "test-bot",
            WriteTokenHash = "hash",
            WriteTokenSalt = "salt"
        };
        var site = new Site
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
        var command = new UpdateSiteCommand
        {
            SiteId = siteId,
            BotName = "test-bot",
            WriteToken = "valid-token",
            IsPublished = true
        };
        _siteRepo.GetByIdAsync(siteId, Arg.Any<CancellationToken>()).Returns(site);
        _botRepo.GetByBotNameAsync("test-bot", Arg.Any<CancellationToken>()).Returns(bot);
        _tokenService.ValidateToken("valid-token", bot.WriteTokenHash, bot.WriteTokenSalt).Returns(true);

        var sut = CreateSut();
        var result = await sut.Handle(command, CancellationToken.None);

        result.Title.Should().Be("Old Title");
        result.Description.Should().Be("Old Desc");
        result.HtmlTemplate.Should().Be("<html>Old</html>");
        result.MarkdownContent.Should().Be("# Old");
        result.IsPublished.Should().BeTrue();
    }
}
