using System.Globalization;
using System.Text.RegularExpressions;

namespace Application.Common.Previews;

/// <summary>
/// Deezer's preview links are signed and expire (<c>cdnt-preview.dzcdn.net/…?hdnea=exp=1729…~hmac=…</c>),
/// unlike iTunes (<c>audio-ssl.itunes.apple.com</c>) and Spotify (<c>p.scdn.co/mp3-preview/…</c>)
/// links. A stored Deezer link therefore stops playing after a while and has to be looked up again.
/// </summary>
public static partial class PreviewUrlExpiry
{
    [GeneratedRegex(@"[?&~=]exp=(\d{9,11})", RegexOptions.CultureInvariant)]
    private static partial Regex ExpParameter();

    /// <summary>When a signed preview link stops working, or null for links that don't expire.</summary>
    public static DateTimeOffset? ExpiresAt(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var match = ExpParameter().Match(url);
        return match.Success && long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
    }

    /// <summary>Whether a link has expired or will within <paramref name="validFor"/>.</summary>
    public static bool NeedsRefresh(string? url, DateTimeOffset now, TimeSpan validFor) =>
        ExpiresAt(url) is { } expires && expires <= now + validFor;

    /// <summary>
    /// How long a looked-up link may be cached: <paramref name="max"/>, but never past its own expiry
    /// (minus a safety margin). Zero means don't cache it.
    /// </summary>
    public static TimeSpan CacheDuration(string? url, DateTimeOffset now, TimeSpan max)
    {
        if (ExpiresAt(url) is not { } expires)
        {
            return max;
        }

        var left = expires - now - TimeSpan.FromMinutes(10);
        return left <= TimeSpan.Zero ? TimeSpan.Zero : left < max ? left : max;
    }
}
