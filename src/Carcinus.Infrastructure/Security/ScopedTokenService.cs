using Carcinus.Domain.Interfaces;
using Carcinus.Infrastructure.Security;

namespace Carcinus.Infrastructure.Security;

internal sealed class ScopedTokenService : IScopedTokenService
{
    private readonly TokenService _tokenService = new();

    public bool HasScope(string token, string hash, string salt, TokenScope requiredScope)
    {
        if (!_tokenService.ValidateToken(token, hash, salt))
            return false;
        return (requiredScope & TokenScope.All) == requiredScope;
    }
}
