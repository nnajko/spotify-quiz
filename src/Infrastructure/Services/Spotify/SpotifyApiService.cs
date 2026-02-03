using Application.Abstractions.Interfaces;
using Application.Common.Models;

using SharedKernel;

namespace Infrastructure.Services.Spotify;

internal sealed class SpotifyApiService(
    SpotifyAuthHttpClient spotifyAuthHttpClient,
    SpotifyHttpClient spotifyHttpClient,
    AuthTokenAccessorService authTokenAccessorService
) : ISpotifyApiService
{
    public async Task<Result<Track>> GetTrackAsync(string trackId)
    {
        var accessToken = await GetAccessTokenAsync().ConfigureAwait(false);
        if (accessToken.IsFailure)
        {
            return Result.Failure<Track>(accessToken.ApplicationError);
        }

        return await spotifyHttpClient.GetTrackAsync(accessToken.Value, trackId).ConfigureAwait(false);
    }

    private async Task<Result<string>> GetAccessTokenAsync()
    {
        if (!authTokenAccessorService.IsExpired)
        {
            return authTokenAccessorService.AccessToken;
        }

        var authToken = await spotifyAuthHttpClient.GetTokenAsync().ConfigureAwait(false);
        if (authToken.IsFailure)
        {
            return Result.Failure<string>(authToken.ApplicationError);
        }

        authTokenAccessorService.SetAuthToken(authToken.Value);
        return authToken.Value.AccessToken;
    }
}
