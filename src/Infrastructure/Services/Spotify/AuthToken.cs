namespace Infrastructure.Services.Spotify;

internal sealed record AuthToken
{
    public string AccessToken { get; init; } = string.Empty;

    public DateTime Expires { private get; init; } = DateTime.UtcNow;

    public bool IsExpired => DateTime.UtcNow >= Expires;
}
