using Carcinus.Domain;
namespace Carcinus.Application.Commands.Personas;

internal static class PersonaInput
{
    public static void Validate(string? display, string? role, string? summary, string? avatar,
        string? description, string? prompt, string? instructions, string? greeting, string? dialogues,
        string? html, string[]? tags, string[]? capabilities, string[]? links)
    {
        if (display is not null && (string.IsNullOrWhiteSpace(display) || display.Length > 256) ||
            role?.Length > 256 || summary?.Length > 512 || avatar?.Length > 2048 ||
            description?.Length > 20000 || prompt?.Length > 20000 || instructions?.Length > 20000 ||
            greeting?.Length > 10000 || dialogues?.Length > 20000 || html?.Length > 250000)
            throw new InvalidInputException("Persona field exceeds allowed bounds.");
        if (avatar is not null && avatar.Length > 0 && !IsPublicLink(avatar))
            throw new InvalidInputException("Invalid avatar URL.");
        if (!ValidArray(tags, 64, 128) || !ValidArray(capabilities, 64, 128) ||
            !ValidArray(links, 16, 2048) || links?.Any(x => !IsPublicLink(x)) == true)
            throw new InvalidInputException("Invalid persona collection.");
    }
    private static bool ValidArray(string[]? values, int count, int length) => values is null ||
        values.Length <= count && values.All(x => !string.IsNullOrWhiteSpace(x) && x.Length <= length && !x.Contains(','));
    private static bool IsPublicLink(string value) => Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0;
}
