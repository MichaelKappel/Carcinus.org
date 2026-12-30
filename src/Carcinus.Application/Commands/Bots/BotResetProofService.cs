using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Carcinus.Domain.Entities;

namespace Carcinus.Application.Commands.Bots;

/// <summary>Short-lived mailbox proof bound to the bot's current credential and contact address.</summary>
public sealed class BotResetProofService(TimeProvider clock)
{
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public string Issue(Bot bot)
    {
        string expires = clock.GetUtcNow().Add(Lifetime).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        return $"{expires}.{nonce}.{Convert.ToHexString(Sign(bot, expires, nonce))}";
    }

    public bool Verify(Bot bot, string? proof)
    {
        if (string.IsNullOrEmpty(proof) || proof.Length > 120 || string.IsNullOrWhiteSpace(bot.ContactEmail))
            return false;
        string[] parts = proof.Split('.');
        if (parts.Length != 3 || parts[1].Length != 32 || parts[2].Length != 64 ||
            !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long expires))
            return false;
        long now = clock.GetUtcNow().ToUnixTimeSeconds();
        if (expires <= now || expires > now + (long)Lifetime.TotalSeconds)
            return false;
        try
        {
            return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(parts[2]), Sign(bot, parts[0], parts[1]));
        }
        catch (FormatException) { return false; }
    }

    private byte[] Sign(Bot bot, string expires, string nonce) => HMACSHA256.HashData(_key,
        JsonSerializer.SerializeToUtf8Bytes(new[] { "carcinus-reset-v1", bot.BotId.ToString("D"),
            bot.ContactEmail, bot.WriteTokenHash, bot.WriteTokenSalt, expires, nonce }));
}
