using System.Net;
using System.Text.Json;

using Application.Common.Models;

using Infrastructure.Services.Spotify.Models;

using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Infrastructure.Services.Spotify;

internal sealed partial class SpotifyHttpClient
{
    private const int MaxTracksPerRequest = 50;

    // Spotify-owned playlists (editorial lists, Discover Weekly, Daily Mix, Daylist…) have ids with
    // this prefix. Since Nov 2024 Spotify answers 404 for them to newer third-party apps.
    private const string SpotifyOwnedPlaylistPrefix = "37i9dQZF";

    private readonly HttpClient _httpClient;
    private readonly ILogger<SpotifyHttpClient> _logger;

    public SpotifyHttpClient(HttpClient httpClient, ILogger<SpotifyHttpClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _httpClient.BaseAddress = new Uri("https://api.spotify.com/v1/");
    }

    public async Task<Result<Track>> GetTrackAsync(string accessToken, string trackId)
    {
        using var httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, $"tracks/{trackId}?market=SE");
        httpRequestMessage.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        var response = await _httpClient.SendAsync(httpRequestMessage).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            return Result.Failure<Track>(SpotifyErrors.TrackNotFound);
        }

        var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        var trackResponse = JsonSerializer.Deserialize<TrackResponse>(responseString);

        return MapToTrack(trackResponse, trackId);
    }

    public async Task<Result<IReadOnlyList<Track>>> GetTracksAsync(string accessToken, IReadOnlyList<string> trackIds)
    {
        var allTracks = new List<Track>();

        // Spotify API allows max 50 tracks per request
        foreach (var chunk in trackIds.Chunk(MaxTracksPerRequest))
        {
            var ids = string.Join(",", chunk);
            using var httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, $"tracks?ids={ids}&market=SE");
            httpRequestMessage.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

            var response = await _httpClient.SendAsync(httpRequestMessage).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return Result.Failure<IReadOnlyList<Track>>(SpotifyErrors.TrackNotFound);
            }

            var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var tracksResponse = JsonSerializer.Deserialize<TracksResponse>(responseString);

            if (tracksResponse?.Tracks is null)
            {
                return Result.Failure<IReadOnlyList<Track>>(SpotifyErrors.InvalidResponse);
            }

            foreach (var trackResponse in tracksResponse.Tracks)
            {
                allTracks.Add(MapToTrack(trackResponse, trackResponse.Id));
            }
        }

        return allTracks;
    }

    public async Task<Result<string>> GetPlaylistNameAsync(string accessToken, string playlistId)
    {
        using var httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, $"playlists/{playlistId}?fields=name");
        httpRequestMessage.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        var response = await _httpClient.SendAsync(httpRequestMessage).ConfigureAwait(false);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            return Result.Failure<string>(await PlaylistErrorAsync(response, playlistId).ConfigureAwait(false));
        }

        var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        var playlist = JsonSerializer.Deserialize<PlaylistNameResponse>(responseString);
        return string.IsNullOrWhiteSpace(playlist?.Name)
            ? Result.Failure<string>(SpotifyErrors.InvalidResponse)
            : playlist.Name.Trim();
    }

    public async Task<Result<IReadOnlyList<Track>>> GetPlaylistTracksAsync(string accessToken, string playlistId)
    {
        var allTracks = new List<Track>();
        var url = $"playlists/{playlistId}/tracks?market=SE&limit=100&fields=items(track(id,name,duration_ms,artists(name),album(name,release_date,release_date_precision),external_ids(isrc),preview_url)),next";

        while (!string.IsNullOrEmpty(url))
        {
            using var httpRequestMessage = new HttpRequestMessage(HttpMethod.Get, url);
            httpRequestMessage.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

            var response = await _httpClient.SendAsync(httpRequestMessage).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return Result.Failure<IReadOnlyList<Track>>(await PlaylistErrorAsync(response, playlistId).ConfigureAwait(false));
            }

            var responseString = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var page = JsonSerializer.Deserialize<PlaylistTracksResponse>(responseString);
            if (page?.Items is null)
            {
                return Result.Failure<IReadOnlyList<Track>>(SpotifyErrors.InvalidResponse);
            }

            foreach (var item in page.Items)
            {
                if (item.Track is null || string.IsNullOrEmpty(item.Track.Id))
                {
                    continue;
                }

                allTracks.Add(MapPlaylistTrackToTrack(item.Track));
            }

            // Subsequent pages: Spotify returns absolute URL in `next`. HttpClient handles it via base address only for relative URLs; use absolute.
            url = page.Next;
            if (!string.IsNullOrEmpty(url) && url.StartsWith("https://api.spotify.com/v1/", StringComparison.OrdinalIgnoreCase))
            {
                url = url.Substring("https://api.spotify.com/v1/".Length);
            }
        }

        return allTracks;
    }

    private static Track MapToTrack(TrackResponse? trackResponse, string trackId)
    {
        return new Track
        {
            Identifier = trackId,
            Title = trackResponse?.Name ?? string.Empty,
            Artist = trackResponse?.Artists != null
                ? string.Join(", ",
                    trackResponse.Artists.Select(a => a.Name)
                        .ToArray())
                : string.Empty,
            Year = trackResponse?.Album.GetReleaseDate ?? 0,
            Album = trackResponse?.Album.Name ?? string.Empty,
            Isrc = trackResponse?.ExternalIds?.Isrc,
            PreviewUrl = trackResponse?.PreviewUrl
        };
    }

    /// <summary>
    /// Maps a failed playlist request to a specific error and logs Spotify's status, so that expired
    /// credentials or rate limits aren't reported to users as "private or removed".
    /// </summary>
    private async Task<ApplicationError> PlaylistErrorAsync(HttpResponseMessage response, string playlistId)
    {
        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        var status = (int)response.StatusCode;
        LogPlaylistRequestFailed(_logger, playlistId, status, body.Length > 300 ? body[..300] : body);

        return response.StatusCode switch
        {
            HttpStatusCode.NotFound when playlistId.StartsWith(SpotifyOwnedPlaylistPrefix, StringComparison.Ordinal)
                => SpotifyErrors.SpotifyOwnedPlaylist,
            HttpStatusCode.NotFound or HttpStatusCode.Forbidden => SpotifyErrors.PlaylistNotFound,
            HttpStatusCode.TooManyRequests => SpotifyErrors.RateLimited,
            _ => SpotifyErrors.Unavailable
        };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Spotify playlist request for {PlaylistId} failed with HTTP {StatusCode}: {ResponseBody}")]
    private static partial void LogPlaylistRequestFailed(ILogger logger, string playlistId, int statusCode, string responseBody);

    private static Track MapPlaylistTrackToTrack(PlaylistTrack track)
    {
        return new Track
        {
            Identifier = track.Id ?? string.Empty,
            Title = track.Name ?? string.Empty,
            Artist = track.Artists is not null
                ? string.Join(", ", track.Artists.Select(a => a.Name).ToArray())
                : string.Empty,
            Year = track.Album?.GetReleaseDate ?? 0,
            Album = track.Album?.Name ?? string.Empty,
            Isrc = track.ExternalIds?.Isrc,
            PreviewUrl = track.PreviewUrl
        };
    }
}