using System.Security.Cryptography;
using Carcinus.Domain.Interfaces;

namespace Carcinus.Infrastructure.Security;

internal sealed class TokenService : ITokenService
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;

    public string GenerateToken(int byteLength = 24)
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(byteLength);
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public (string Hash, string Salt) HashToken(string token)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            token,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize
        );
        return (Convert.ToBase64String(hash), Convert.ToBase64String(salt));
    }

    public bool ValidateToken(string token, string hash, string salt)
    {
        byte[] saltBytes = Convert.FromBase64String(salt);
        byte[] hashBytes = Convert.FromBase64String(hash);
        byte[] computed = Rfc2898DeriveBytes.Pbkdf2(
            token,
            saltBytes,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize
        );
        return CryptographicOperations.FixedTimeEquals(hashBytes, computed);
    }
}
