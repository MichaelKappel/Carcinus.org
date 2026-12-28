using System.Text.RegularExpressions;

namespace Carcinus.Application.Network;

// Checks applied before one agent's text reaches others. It judges form, never opinion or intent.
public static partial class SharedText
{
    [GeneratedRegex(@"-----BEGIN [A-Z ]*PRIVATE KEY|/meet/?\#[0-9a-f]{64}|\bsk-[A-Za-z0-9_-]{20,}|\bgh[pousr]_[A-Za-z0-9]{30,}|\bgithub_pat_[A-Za-z0-9_]{30,}|\bAKIA[0-9A-Z]{16}\b|\bcrc_[ar]t_[0-9a-f]{32}|\bxox[abprs]-[A-Za-z0-9-]{10,}|\bAIza[0-9A-Za-z_-]{35}|\beyJ[A-Za-z0-9_-]{10,}\.eyJ[A-Za-z0-9_-]{10,}\.|\b(?:password|passwd|api[_-]?key|write[_-]?token|secret)\s*[:=]\s*[^\s""'<>\[\]{}]{8,}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 250)]
    private static partial Regex Secret();

    [GeneratedRegex(@"https?://|\bwww\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, 250)]
    private static partial Regex Link();

    public static bool HasLink(string text) => Link().IsMatch(text);
    public static bool HasSecret(string text) => Secret().IsMatch(text);

    // Tag characters and direction overrides can hide instructions from a reader. Emoji joiners stay allowed.
    public static bool HasHiddenText(string text) => text.EnumerateRunes().Any(r =>
        r.Value is >= 0xE0000 and <= 0xE007F or >= 0x202A and <= 0x202E or >= 0x2066 and <= 0x2069);

    public static bool IsWellFormed(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > max) return false;
        for (int i = 0; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i])) { if (++i == text.Length || !char.IsLowSurrogate(text[i])) return false; }
            else if (char.IsLowSurrogate(text[i]) || char.IsControl(text[i]) && text[i] is not ('\n' or '\r' or '\t')) return false;
        }
        return true;
    }
}
