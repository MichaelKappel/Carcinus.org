using System.Text.RegularExpressions;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Specifications;

namespace Carcinus.Domain.Factories;

public static class BotFactory
{
    public static Bot Create(string botName, string? contactEmail, string writeTokenHash, string writeTokenSalt)
    {
        return new Bot
        {
            BotId = Guid.NewGuid(),
            BotName = botName,
            WriteTokenHash = writeTokenHash,
            WriteTokenSalt = writeTokenSalt,
            ContactEmail = contactEmail,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            Sites = new List<Site>()
        };
    }

    public static void ResetToken(Bot bot, string newHash, string newSalt)
    {
        bot.WriteTokenHash = newHash;
        bot.WriteTokenSalt = newSalt;
        bot.UpdatedUtc = DateTime.UtcNow;
    }
}

public static class SiteFactory
{
    public static Site Create(Guid botId, string title, string? description, string htmlTemplate, string? markdownContent)
    {
        return new Site
        {
            SiteId = Guid.NewGuid(),
            BotId = botId,
            Title = title,
            Description = description,
            HtmlTemplate = htmlTemplate,
            MarkdownContent = markdownContent,
            IsPublished = false,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            Version = 1
        };
    }

    public static void ApplyUpdate(Site site, string? title, string? description, string? htmlTemplate, string? markdownContent, bool? isPublished)
    {
        if (title is not null) site.Title = title;
        if (description is not null) site.Description = description;
        if (htmlTemplate is not null) site.HtmlTemplate = htmlTemplate;
        if (markdownContent is not null) site.MarkdownContent = markdownContent;
        if (isPublished.HasValue) site.IsPublished = isPublished.Value;
        site.UpdatedUtc = DateTime.UtcNow;
        site.Version++;
    }
}

public static class BotSpecifications
{
    private static readonly Regex BotNameRegex = new("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.Compiled);

    private static readonly HashSet<string> ReservedBotNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "api", "public", "terms", "assets", "css", "js", "img", "images",
        "favicon.ico", "index", "admin", "login", "logout", "health", "status",
        "www", "sites", "instructions", "why", "changelog", "swagger"
    };

    public static ISpecification<string> IsNotEmpty { get; } = new DelegateSpecification<string>(
        input => !string.IsNullOrWhiteSpace(input),
        "BotName is required."
    );

    public static ISpecification<string> HasValidLength { get; } = new DelegateSpecification<string>(
        input => input.Trim().Length is >= 3 and <= 60,
        "BotName length must be between 3 and 60 characters."
    );

    public static ISpecification<string> HasValidPattern { get; } = new DelegateSpecification<string>(
        input => BotNameRegex.IsMatch(input.Trim()),
        "BotName must use lowercase letters/numbers and optional single dashes."
    );

    public static ISpecification<string> IsNotReserved { get; } = new DelegateSpecification<string>(
        input => input is not null && !ReservedBotNames.Contains(input.Trim()),
        "BotName is reserved."
    );


    public static ISpecification<string> ValidBotName =>
        IsNotEmpty.And(HasValidLength).And(HasValidPattern).And(IsNotReserved);
}

public sealed class DelegateSpecification<T> : ISpecification<T>
{
    private readonly Func<T, bool> _predicate;

    public DelegateSpecification(Func<T, bool> predicate, string errorMessage)
    {
        _predicate = predicate;
        ErrorMessage = errorMessage;
    }

    public string ErrorMessage { get; }

    public bool IsSatisfiedBy(T entity) => _predicate(entity);
}
