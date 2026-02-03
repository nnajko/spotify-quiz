using System.Text.Json.Serialization;

namespace Infrastructure.Services.Spotify.Models;

internal sealed class AuthTokenResponse
{
    [JsonPropertyName("access_token")] public required string AccessToken { get; init; }

    [JsonPropertyName("expires_in")] public required int ExpiresIn { get; init; }
}
