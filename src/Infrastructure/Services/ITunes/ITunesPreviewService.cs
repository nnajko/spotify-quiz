using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

using Application.Common.Constants;
using Application.Common.Interfaces;
using Application.Common.Previews;

using Infrastructure.Services.Previews;

namespace Infrastructure.Services.ITunes;

internal sealed class ITunesPreviewService(HttpClient httpClient, ICacheService cacheService) : IPreviewSource
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromDays(30);

    public string Name => "itunes";

    public async Task<string?> LookupAsync(string? isrc, string artist, string title, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(isrc))
        {
            var byIsrc = await LookupByIsrcAsync(isrc, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(byIsrc))
            {
                return byIsrc;
            }
        }

        return await LookupByQueryAsync(artist, title, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string?> LookupByIsrcAsync(string isrc, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeys.ITunesPreviewByIsrc(isrc);
        var cached = cacheService.GetValue<string?>(cacheKey);
        if (cached is not null)
        {
            return cached.Length == 0 ? null : cached;
        }

        var url = $"lookup?isrc={Uri.EscapeDataString(isrc)}&entity=song&limit=1";
        var preview = await FetchFirstPreviewAsync(url, cancellationToken).ConfigureAwait(false);
        cacheService.SetValue(cacheKey, preview ?? string.Empty, CacheDuration);
        return preview;
    }

    private async Task<string?> LookupByQueryAsync(string artist, string title, CancellationToken cancellationToken)
    {
        // Search with the primary artist and the title without version info ("- Remastered 2011",
        // "(feat. X)"), then only accept a result that really is the same song.
        var queryArtist = PreviewSearchText.PrimaryArtist(artist);
        var queryTitle = PreviewSearchText.CleanTitle(title);
        if (queryArtist.Length == 0 || queryTitle.Length == 0)
        {
            return null;
        }

        var cacheKey = CacheKeys.ITunesPreviewByQuery(queryArtist, queryTitle);
        var cached = cacheService.GetValue<string?>(cacheKey);
        if (cached is not null)
        {
            return cached.Length == 0 ? null : cached;
        }

        var term = Uri.EscapeDataString($"{queryArtist} {queryTitle}");
        var url = $"search?term={term}&entity=song&limit={SearchResultLimit}";
        var preview = await FetchMatchingPreviewAsync(url, queryArtist, queryTitle, cancellationToken).ConfigureAwait(false);
        cacheService.SetValue(cacheKey, preview ?? string.Empty, CacheDuration);
        return preview;
    }

    private const int SearchResultLimit = 5;

    private async Task<string?> FetchMatchingPreviewAsync(string relativeUrl, string artist, string title, CancellationToken cancellationToken)
    {
        var results = await FetchResultsAsync(relativeUrl, cancellationToken).ConfigureAwait(false);
        return results?
            .FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PreviewUrl)
                                 && PreviewSearchText.IsSameSong(artist, title, r.ArtistName, r.TrackName))?
            .PreviewUrl;
    }

    private async Task<string?> FetchFirstPreviewAsync(string relativeUrl, CancellationToken cancellationToken)
    {
        var results = await FetchResultsAsync(relativeUrl, cancellationToken).ConfigureAwait(false);
        return results?.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PreviewUrl))?.PreviewUrl;
    }

    private async Task<ITunesResult[]?> FetchResultsAsync(string relativeUrl, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, relativeUrl);
            var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<ITunesSearchResponse>(json)?.Results;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Caller cancelled — propagate.
            throw;
        }
#pragma warning disable CA1031 // intentional: treat any iTunes failure (timeout, network, parse, both Polly v7+v8 timeout types) as "no preview" so a single slow lookup can't kill a batch.
        catch (Exception)
        {
            return null;
        }
#pragma warning restore CA1031
    }

    private sealed class ITunesSearchResponse
    {
        [JsonPropertyName("results")]
        public ITunesResult[]? Results { get; init; }
    }

    private sealed class ITunesResult
    {
        [JsonPropertyName("previewUrl")]
        public string? PreviewUrl { get; init; }

        [JsonPropertyName("artistName")]
        public string? ArtistName { get; init; }

        [JsonPropertyName("trackName")]
        public string? TrackName { get; init; }
    }
}
