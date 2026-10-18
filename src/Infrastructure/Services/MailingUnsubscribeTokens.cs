using System.Security.Cryptography;
using System.Text;

using Application.Common.Interfaces;

using Infrastructure.Options;

using Microsoft.Extensions.Options;

namespace Infrastructure.Services;

/// <summary>
/// Unsubscribe token = base64url(user id ‖ first 16 bytes of HMAC-SHA256(key, user id)). The key
/// is derived from the JWT secret with a purpose label, so no new secret has to be configured and
/// a JWT can never be mistaken for an unsubscribe token or vice versa.
/// </summary>
internal sealed class MailingUnsubscribeTokens : IMailingUnsubscribeTokens
{
    private const int MacLength = 16;
    private readonly byte[] _key;

    public MailingUnsubscribeTokens(IOptions<JwtOptions> jwtOptions)
        : this(jwtOptions.Value.Secret)
    {
    }

    internal MailingUnsubscribeTokens(string secret)
    {
        _key = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), "quizlas:mailing-unsubscribe:v1"u8);
    }

    public string Create(Guid userId)
    {
        var id = userId.ToByteArray();
        var token = new byte[id.Length + MacLength];
        id.CopyTo(token, 0);
        Mac(id).AsSpan(0, MacLength).CopyTo(token.AsSpan(id.Length));
        return Base64UrlEncode(token);
    }

    public Guid? Validate(string? token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 64)
        {
            return null;
        }

        byte[] bytes;
        try
        {
            bytes = Base64UrlDecode(token.Trim());
        }
        catch (FormatException)
        {
            return null;
        }

        if (bytes.Length != 16 + MacLength)
        {
            return null;
        }

        var id = bytes.AsSpan(0, 16).ToArray();
        var expected = Mac(id).AsSpan(0, MacLength);
        return CryptographicOperations.FixedTimeEquals(expected, bytes.AsSpan(16)) ? new Guid(id) : null;
    }

    private byte[] Mac(byte[] userId) => HMACSHA256.HashData(_key, userId);

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 += (base64.Length % 4) switch { 2 => "==", 3 => "=", _ => string.Empty };
        return Convert.FromBase64String(base64);
    }
}
