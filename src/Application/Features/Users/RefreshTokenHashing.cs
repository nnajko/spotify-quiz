using System.Security.Cryptography;
using System.Text;

namespace Application.Features.Users;

/// <summary>
/// Refresh tokens are stored as SHA-256 hashes, so a database leak doesn't hand out live sessions.
/// Tokens issued before hashing was introduced are still stored raw (44-character base64, never a
/// 64-character hash), so lookups also accept a raw match on rows that aren't hash-shaped. That way a
/// stored hash can't be replayed as a token. Remove the fallback once old tokens have rotated or
/// expired (refresh tokens live 7 days).
/// </summary>
internal static class RefreshTokenHashing
{
    /// <summary>Length of a stored hash (SHA-256 as lowercase hex).</summary>
    public const int HashLength = 64;

    public static string Hash(string rawToken) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
