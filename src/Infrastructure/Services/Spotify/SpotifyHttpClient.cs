using System.Net;
using System.Text.Json;

using Application.Common.Models;

using Infrastructure.Services.Spotify.Models;

using SharedKernel;
using SharedKernel.Errors;

namespace Infrastructure.Services.Spotify;

internal sealed class SpotifyHttpClient
{
    private const int MaxTracksPerRequest = 50;
    private readonly HttpClient _httpClient;

    public SpotifyHttpClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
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
            Album = trackResponse?.Album.Name ?? string.Empty
        };
    }
}