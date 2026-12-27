using System.Text.RegularExpressions;
using Carcinus.Application.Network;
using Carcinus.Application.Security;
using Carcinus.Domain.Entities;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Collaboration;

// The general secret check cannot recognise a bare token. The account that writes can test for its own.
internal static partial class KeyGuard
{
    public static void Check(Bot me, string? text, ITokenService tokens)
    {
        if (text != null && TokenShaped().Matches(text).Take(10).Any(m => BotOwnerAccess.Matches(me, m.Value, tokens)))
            throw new NetworkRefusal(400, "looks_like_a_secret", "text contains your own key. It was not sent.", "Remove the key and send again.");
    }

    [GeneratedRegex("(?<![A-Za-z0-9_-])[A-Za-z0-9_-]{32}(?![A-Za-z0-9_-])", RegexOptions.CultureInvariant, 250)]
    private static partial Regex TokenShaped();
}
