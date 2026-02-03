using System.Net;
using System.Text.Json;

using Infrastructure.Options;
using Infrastructure.Services.Spotify.Models;

using Microsoft.Extensions.Options;

using SharedKernel;
using SharedKernel.Errors;

namespace Infrastructure.Services.Spotify;

internal sealed class SpotifyAuthHttpClient
{
    private readonly HttpClient _httpClient;

    public SpotifyAuthHttpClient(HttpClient httpClient, IOptions<SpotifyOptions> spotifyOptions)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri("https://accounts.spotify.com/");

        var bytes = System.Text.Encoding.UTF8.GetBytes(spotifyOptions.Value.ClientId + ":" +
                                                       spotifyOptions.Value.ClientSecret);
        var encoded = Convert.ToBase64String(bytes);
        _httpClient.DefaultRequestHeaders.Add(nameof(HttpRequestHeader.Authorization), $"Basic {encoded}");
    }

    public async Task<Result<AuthToken>> GetTokenAsync()
    {
        using var httpRequestMessage = new HttpRequestMessage(HttpMethod.Post, "api/token");
        var data = new[] { new KeyValuePair<string, string>("grant_type", "client_credentials") };
        httpRequestMessage.Content = new FormUrlEncodedContent(data);
        var response = await _httpClient.SendAsync(httpRequestMessage).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.OK)
        {
            var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var authToken = JsonSerializer.Deserialize<AuthTokenResponse>(responseString);
            if (authToken != null)
            {
                return new AuthToken
                {
                    AccessToken = authToken.AccessToken,
                    Expires = DateTime.UtcNow.AddSeconds(authToken.ExpiresIn - 60)
                };
            }
        }

        return Result.Failure<AuthToken>(SpotifyErrors.AuthFailed);
    }
}
