namespace Carcinus.Domain.Interfaces;

public enum TokenScope
{
    UpdateContent = 1,
    UpdateMetadata = 2,
    DeleteSite = 4,
    ResetToken = 8,
    ViewDiagnostics = 16,
    All = UpdateContent | UpdateMetadata | DeleteSite | ResetToken | ViewDiagnostics
}

public interface IScopedTokenService
{
    bool HasScope(string token, string hash, string salt, TokenScope requiredScope);
}
