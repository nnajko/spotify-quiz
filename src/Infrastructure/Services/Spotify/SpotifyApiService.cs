using Application.Abstractions.Interfaces;
using Application.Common.Constants;
using Application.Common.Interfaces;
using Application.Common.Models;

using SharedKernel;

namespace Infrastructure.Services.Spotify;

internal sealed class SpotifyApiService(
    SpotifyAuthHttpClient spotifyAuthHttpClient,
    SpotifyHttpClient spotifyHttpClient,
    AuthTokenAccessorService authTokenAccessorService,
    ICacheService cacheService
) : ISpotifyApiService
{
    private static readonly TimeSpan TrackCacheDuration = TimeSpan.FromHours(24);

    public async Task<Result<Track>> GetTrackAsync(string trackId)
    {
        // Try to get from cache first
        var cacheKey = CacheKeys.SpotifyTrack(trackId);
        var cachedTrack = cacheService.GetValue<Track>(cacheKey);
        if (cachedTrack is not null)
        {
            return cachedTrack;
        }

        var accessToken = await GetAccessTokenAsync().ConfigureAwait(false);
        if (accessToken.IsFailure)
        {
            return Result.Failure<Track>(accessToken.ApplicationError);
        }

        var result = await spotifyHttpClient.GetTrackAsync(accessToken.Value, trackId).ConfigureAwait(false);

        // Cache successful results
        if (result.IsSuccess)
        {
            cacheService.SetValue(cacheKey, result.Value, TrackCacheDuration);
        }

        return result;
    }

    public async Task<Result<IReadOnlyList<Track>>> GetTracksAsync(IReadOnlyList<string> trackIds)
    {
        var cachedTracks = new List<Track>();
        var uncachedIds = new List<string>();

        // Check cache for each track
        foreach (var trackId in trackIds)
        {
            var cacheKey = CacheKeys.SpotifyTrack(trackId);
            var cachedTrack = cacheService.GetValue<Track>(cacheKey);
            if (cachedTrack is not null)
            {
                cachedTracks.Add(cachedTrack);
            }
            else
            {
                uncachedIds.Add(trackId);
            }
        }

        // Fetch uncached tracks from Spotify
        if (uncachedIds.Count > 0)
        {
            var accessToken = await GetAccessTokenAsync().ConfigureAwait(false);
            if (accessToken.IsFailure)
            {
                return Result.Failure<IReadOnlyList<Track>>(accessToken.ApplicationError);
            }

            var result = await spotifyHttpClient.GetTracksAsync(accessToken.Value, uncachedIds).ConfigureAwait(false);
            if (result.IsFailure)
            {
                return result;
            }

            // Cache newly fetched tracks
            foreach (var track in result.Value)
            {
                var cacheKey = CacheKeys.SpotifyTrack(track.Identifier);
                cacheService.SetValue(cacheKey, track, TrackCacheDuration);
                cachedTracks.Add(track);
            }
        }

        return cachedTracks;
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