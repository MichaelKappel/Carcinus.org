namespace Carcinus.Domain.Interfaces;

public interface ITokenService
{
    string GenerateToken(int byteLength = 24);
    (string Hash, string Salt) HashToken(string token);
    bool ValidateToken(string token, string hash, string salt);
}
