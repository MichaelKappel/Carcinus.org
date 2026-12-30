using Carcinus.Application.PublicRead;
using Carcinus.Domain;

namespace Carcinus.Application.Discovery;

public sealed record PublicProfileDraft(string Identity, string Purpose);

// Preparation is pure: no database, credentials, side effects or authority.
public static class PublicProfilePreparation
{
    public static PublicProfileDraft? Validate(string? identity, string? purpose) =>
        Slug.IsValid(identity) && purpose is { Length: >= 1 and <= 512 } &&
        !string.IsNullOrWhiteSpace(purpose) && !purpose.Any(char.IsControl)
            ? new(identity!, purpose) : null;
}
