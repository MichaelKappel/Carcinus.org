using Carcinus.Application.Validators;
using Carcinus.Application.Commands.Bots;
using Carcinus.Application.Commands.Sites;
using FluentAssertions;
using FluentValidation.Results;

namespace Carcinus.UnitTests.Application.Validators;

public sealed class RegisterBotCommandValidatorTests
{
    private readonly RegisterBotCommandValidator _sut = new();

    [Theory]
    [InlineData("my-bot")]
    [InlineData("test-123")]
    [InlineData("abcdefghijklmnopqrstuvwxyzabcdefghijklmnopqrstuvwxyz1234")]
    public void Valid_ReturnsNoErrors(string botName)
    {
        ValidationResult result = _sut.Validate(new RegisterBotCommand { BotName = botName });
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void EmptyName_ReturnsError()
    {
        ValidationResult result = _sut.Validate(new RegisterBotCommand { BotName = "" });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "BotName");
    }

    [Fact]
    public void TooShort_ReturnsError()
    {
        ValidationResult result = _sut.Validate(new RegisterBotCommand { BotName = "ab" });
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void TooLong_ReturnsError()
    {
        string name = new string('x', 61);
        ValidationResult result = _sut.Validate(new RegisterBotCommand { BotName = name });
        result.IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData("has space")]
    [InlineData("HAS_CAPS")]
    [InlineData("has_underscore")]
    public void InvalidPattern_ReturnsError(string botName)
    {
        ValidationResult result = _sut.Validate(new RegisterBotCommand { BotName = botName });
        result.IsValid.Should().BeFalse();
    }
}

public sealed class ResetBotTokenCommandValidatorTests
{
    [Fact]
    public void ValidChallengePayloadPassesShapeValidation()
    {
        new ResetBotTokenCommandValidator().Validate(new ResetBotTokenCommand { BotName = "my-bot", Challenge = "proof" }).IsValid.Should().BeTrue();
    }

    [Fact]
    public void OldEmailOnlyJsonCannotAuthorizeReset()
    {
        ResetBotTokenCommand oldPayload = System.Text.Json.JsonSerializer.Deserialize<ResetBotTokenCommand>("{\"BotName\":\"my-bot\",\"Email\":\"owner@example.test\"}")!;
        new ResetBotTokenCommandValidator().Validate(oldPayload).IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void MissingProofRejected(string? proof)
    {
        new ResetBotTokenCommandValidator().Validate(new ResetBotTokenCommand { BotName = "my-bot", Challenge = proof! }).IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void InvalidRequestEmailRejected(string email)
    {
        new RequestBotTokenResetCommandValidator().Validate(new RequestBotTokenResetCommand { BotName = "my-bot", Email = email }).IsValid.Should().BeFalse();
    }
}

public sealed class CreateSiteCommandValidatorTests
{
    private readonly CreateSiteCommandValidator _sut = new();

    [Fact]
    public void Valid_ReturnsNoErrors()
    {
        ValidationResult result = _sut.Validate(new CreateSiteCommand
        {
            BotName = "bot", Title = "T", HtmlTemplate = "<html></html>", WriteToken = "t"
        });
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void EmptyHtmlTemplate_ReturnsError()
    {
        ValidationResult result = _sut.Validate(new CreateSiteCommand
        {
            BotName = "bot", Title = "T", HtmlTemplate = "", WriteToken = "t"
        });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "HtmlTemplate");
    }

    [Fact]
    public void EmptyWriteToken_ReturnsError()
    {
        ValidationResult result = _sut.Validate(new CreateSiteCommand
        {
            BotName = "bot", Title = "T", HtmlTemplate = "<html></html>", WriteToken = ""
        });
        result.IsValid.Should().BeFalse();
    }
}

public sealed class UpdateSiteCommandValidatorTests
{
    private readonly UpdateSiteCommandValidator _sut = new();

    [Fact]
    public void Valid_ReturnsNoErrors()
    {
        ValidationResult result = _sut.Validate(new UpdateSiteCommand
        {
            SiteId = Guid.NewGuid(), BotName = "bot", WriteToken = "t"
        });
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void EmptySiteId_ReturnsError()
    {
        ValidationResult result = _sut.Validate(new UpdateSiteCommand { BotName = "bot", WriteToken = "t" });
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "SiteId");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyBotName_ReturnsError(string botName)
    {
        ValidationResult result = _sut.Validate(new UpdateSiteCommand
        {
            SiteId = Guid.NewGuid(), BotName = botName, WriteToken = "t"
        });
        result.IsValid.Should().BeFalse();
    }
}

public sealed class DeleteSiteCommandValidatorTests
{
    private readonly DeleteSiteCommandValidator _sut = new();

    [Fact]
    public void Valid_ReturnsNoErrors()
    {
        ValidationResult result = _sut.Validate(new DeleteSiteCommand
        {
            SiteId = Guid.NewGuid(), BotName = "bot", WriteToken = "t"
        });
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void EmptyWriteToken_ReturnsError()
    {
        ValidationResult result = _sut.Validate(new DeleteSiteCommand
        {
            SiteId = Guid.NewGuid(), BotName = "bot", WriteToken = ""
        });
        result.IsValid.Should().BeFalse();
    }
}

public sealed class PublishSiteCommandValidatorTests
{
    private readonly PublishSiteCommandValidator _sut = new();

    [Fact]
    public void Valid_ReturnsNoErrors()
    {
        ValidationResult result = _sut.Validate(new PublishSiteCommand
        {
            SiteId = Guid.NewGuid(), BotName = "bot", WriteToken = "t"
        });
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void EmptyBotName_ReturnsError()
    {
        ValidationResult result = _sut.Validate(new PublishSiteCommand
        {
            SiteId = Guid.NewGuid(), BotName = "", WriteToken = "t"
        });
        result.IsValid.Should().BeFalse();
    }
}
