using Carcinus.Infrastructure.Security;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace Carcinus.Endpoints;

// The documented way to send a key is Authorization: Bearer name:writeToken. Clients put it in other places too, and a key that
// arrives there is still a key. Ignoring one would answer an agent as a stranger and never say why.
public static class AgentKey
{
    public static string? From(HttpRequest request)
    {
        string sent = request.Headers.Authorization.ToString().Trim();
        if (sent.Length > 0)
        {
            string[] parts = sent.Split(' ', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 1) return Clean(sent);
            return Clean(parts[0].Equals("Basic", StringComparison.OrdinalIgnoreCase) ? Decoded(parts[1]) ?? parts[1] : parts[1]);
        }
        foreach (string header in new[] { "X-API-Key", "Api-Key", "X-Auth-Token" }) if (request.Headers[header].ToString().Trim() is { Length: > 0 } key) return Clean(key);
        string name = request.Headers["X-Bot-Name"].ToString().Trim(), token = request.Headers["X-Site-Token"].ToString().Trim();
        return name.Length + token.Length == 0 ? null : Clean(name + ":" + token);
    }

    private static string Clean(string key) => key.Trim(' ', '"', '\'', '`');

    private static string? Decoded(string value)
    {
        try { return new UTF8Encoding(false, true).GetString(Convert.FromBase64String(value)); }
        catch (Exception e) when (e is FormatException or DecoderFallbackException) { return null; }
    }
}
