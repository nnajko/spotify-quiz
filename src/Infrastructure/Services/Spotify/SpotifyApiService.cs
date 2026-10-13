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
    private static readonly TimeSpan PlaylistCacheDuration = TimeSpan.FromHours(1);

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

    public async Task<Result<IReadOnlyList<Track>>> GetPlaylistTracksAsync(string playlistId)
    {
        var cacheKey = CacheKeys.SpotifyPlaylist(playlistId);
        var cached = cacheService.GetValue<IReadOnlyList<Track>>(cacheKey);
        if (cached is not null)
        {
            return Result.Success(cached);
        }

        var accessToken = await GetAccessTokenAsync().ConfigureAwait(false);
        if (accessToken.IsFailure)
        {
            return Result.Failure<IReadOnlyList<Track>>(accessToken.ApplicationError);
        }

        var result = await spotifyHttpClient.GetPlaylistTracksAsync(accessToken.Value, playlistId).ConfigureAwait(false);
        if (result.IsSuccess)
        {
            cacheService.SetValue(cacheKey, result.Value, PlaylistCacheDuration);

            // Also warm the per-track cache so subsequent GetTrackAsync calls are free.
            foreach (var track in result.Value)
            {
                cacheService.SetValue(CacheKeys.SpotifyTrack(track.Identifier), track, TrackCacheDuration);
            }
        }

        return result;
    }

    public async Task<Result<string>> GetPlaylistNameAsync(string playlistId)
    {
        var cacheKey = CacheKeys.SpotifyPlaylist(playlistId) + "_name";
        var cached = cacheService.GetValue<string>(cacheKey);
        if (cached is not null)
        {
            return cached;
        }

        var accessToken = await GetAccessTokenAsync().ConfigureAwait(false);
        if (accessToken.IsFailure)
        {
            return Result.Failure<string>(accessToken.ApplicationError);
        }

        var result = await spotifyHttpClient.GetPlaylistNameAsync(accessToken.Value, playlistId).ConfigureAwait(false);
        if (result.IsSuccess)
        {
            cacheService.SetValue(cacheKey, result.Value, PlaylistCacheDuration);
        }

        return result;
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