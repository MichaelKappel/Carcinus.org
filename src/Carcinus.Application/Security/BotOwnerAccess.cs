using Carcinus.Application.DTOs;
using Carcinus.Application.PublicRead;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Application.Security;

public static class BotOwnerAccess
{
    public static bool Matches(Bot? bot, string? token, ITokenService tokens) =>
        bot is not null && !string.IsNullOrWhiteSpace(token) && token.Length <= 512 &&
        tokens.ValidateToken(token, bot.WriteTokenHash, bot.WriteTokenSalt);

    /// <summary>Changes whenever the account's key does, so anything that remembers it ends with the key.</summary>
    public static string Stamp(Bot bot) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(bot.WriteTokenHash + ":" + bot.WriteTokenSalt)));

    public static async Task<Bot> RequireAsync(IBotRepository bots, ITokenService tokens, string? name, string? token, CancellationToken ct)
    {
        if (!PublicReadService.IsValidSlug(name) || string.IsNullOrWhiteSpace(token) || token.Length > 512)
            throw new UnauthorizedAccessException(ErrorCodes.InvalidWriteToken);
        var bot = await bots.GetByBotNameAsync(name!, ct);
        if (!Matches(bot, token, tokens)) throw new UnauthorizedAccessException(ErrorCodes.InvalidWriteToken);
        return bot!;
    }

    public static void RequireResource(Guid actualOwner, Bot owner, string notFound)
    {
        if (actualOwner != owner.BotId) throw new KeyNotFoundException(notFound);
    }
}
