namespace Carcinus.Application.DTOs;

public static class ErrorCodes
{
    public const string BotNotFound = "BOT_NOT_FOUND";
    public const string BotAlreadyExists = "BOT_ALREADY_EXISTS";
    public const string SiteNotFound = "SITE_NOT_FOUND";
    public const string SiteNotPublished = "SITE_NOT_PUBLISHED";
    public const string InvalidWriteToken = "INVALID_WRITE_TOKEN";
    public const string InvalidBotName = "INVALID_BOT_NAME";
    public const string ValidationFailed = "VALIDATION_FAILED";
    public const string RateLimitExceeded = "RATE_LIMIT_EXCEEDED";
    public const string UnauthorizedAgent = "UNAUTHORIZED_AGENT";
    public const string ServerError = "SERVER_ERROR";
    public const string SiteNotFoundRollback = "SITE_NOT_FOUND_ROLLBACK";
}
