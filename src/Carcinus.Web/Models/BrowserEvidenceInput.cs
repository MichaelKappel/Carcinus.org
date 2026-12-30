using System.Text;
using Carcinus.Infrastructure.Services;

namespace Carcinus.Web.Models;

public static class BrowserEvidenceInput
{
    public const int MaxFileBytes = 1_000_000;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    // Hashes refer to the actual stored Unicode text. Preserve a BOM as a character and
    // never normalize uploaded newlines. Textarea text is the browser-submitted representation.
    public static async Task<string?> ReadAsync(string? text, IFormFile? file, CancellationToken ct)
    {
        if (file is null) return ValidText(text) ? text : null;
        if (!string.IsNullOrEmpty(text) || file.Length is < 1 or > MaxFileBytes) return null;
        byte[] bytes = new byte[(int)file.Length];
        try
        {
            await using Stream stream = file.OpenReadStream();
            await stream.ReadExactlyAsync(bytes.AsMemory(), ct);
            // Reject a stream that supplies more bytes than its declared length, rather than silently truncating evidence.
            if (await stream.ReadAsync(new byte[1].AsMemory(), ct) != 0) return null;
            string decoded = StrictUtf8.GetString(bytes);
            return ValidText(decoded) ? decoded : null;
        }
        catch (DecoderFallbackException) { return null; }
        catch (EndOfStreamException) { return null; }
    }

    public static bool ValidText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > KnowledgeIngestionService.MaxContent || text.Contains('\0')) return false;
        try { return StrictUtf8.GetByteCount(text) <= MaxFileBytes; }
        catch (EncoderFallbackException) { return false; }
    }
}
