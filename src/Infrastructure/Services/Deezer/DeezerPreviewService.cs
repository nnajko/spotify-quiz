using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

using Application.Common.Constants;
using Application.Common.Interfaces;
using Application.Common.Previews;

using Infrastructure.Services.Previews;

namespace Infrastructure.Services.Deezer;

/// <summary>
/// Looks up 30-second previews from Deezer's free public API. No auth required.
/// Often has different catalogue coverage than iTunes (especially European releases),
/// so it's used as a second fallback after iTunes.
/// </summary>
internal sealed class DeezerPreviewService(HttpClient httpClient, ICacheService cacheService) : IPreviewSource
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromDays(30);

    public string Name => "deezer";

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
        var cacheKey = CacheKeys.DeezerPreviewByIsrc(isrc);
        var cached = cacheService.GetValue<string?>(cacheKey);
        if (cached is not null && !PreviewUrlExpiry.NeedsRefresh(cached, DateTimeOffset.UtcNow, TimeSpan.Zero))
        {
            return cached.Length == 0 ? null : cached;
        }

        // Deezer ISRC endpoint returns a single track object directly, not a search wrapper.
        var url = $"track/isrc:{Uri.EscapeDataString(isrc)}";
        var preview = await FetchTrackPreviewAsync(url, cancellationToken).ConfigureAwait(false);
        CachePreview(cacheKey, preview);
        return preview;
    }

    private async Task<string?> LookupByQueryAsync(string artist, string title, CancellationToken cancellationToken)
    {
        // Same cleaning and match guard as the iTunes lookup.
        var queryArtist = PreviewSearchText.PrimaryArtist(artist);
        var queryTitle = PreviewSearchText.CleanTitle(title);
        if (queryArtist.Length == 0 || queryTitle.Length == 0)
        {
            return null;
        }

        var cacheKey = CacheKeys.DeezerPreviewByQuery(queryArtist, queryTitle);
        var cached = cacheService.GetValue<string?>(cacheKey);
        if (cached is not null && !PreviewUrlExpiry.NeedsRefresh(cached, DateTimeOffset.UtcNow, TimeSpan.Zero))
        {
            return cached.Length == 0 ? null : cached;
        }

        // Plain "artist title" query: Deezer's structured artist:"…" track:"…" syntax currently
        // returns no results. The match guard below rejects covers, karaoke and other songs.
        var query = $"{queryArtist} {queryTitle}";
        var url = $"search?q={Uri.EscapeDataString(query)}&limit=5";
        var preview = await FetchSearchPreviewAsync(url, queryArtist, queryTitle, cancellationToken).ConfigureAwait(false);
        CachePreview(cacheKey, preview);
        return preview;
    }

    // Deezer links are signed and expire, so they're never cached past their own expiry
    private void CachePreview(string cacheKey, string? preview)
    {
        var duration = PreviewUrlExpiry.CacheDuration(preview, DateTimeOffset.UtcNow, CacheDuration);
        if (duration > TimeSpan.Zero)
        {
            cacheService.SetValue(cacheKey, preview ?? string.Empty, duration);
        }
    }

    private async Task<string?> FetchTrackPreviewAsync(string relativeUrl, CancellationToken cancellationToken)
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
            // Deezer returns { error: { ... } } when a track isn't found, but with HTTP 200. Detect that.
            if (json.Contains("\"error\":", StringComparison.Ordinal))
            {
                return null;
            }
            var parsed = JsonSerializer.Deserialize<DeezerTrack>(json);
            return string.IsNullOrWhiteSpace(parsed?.Preview) ? null : parsed.Preview;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // intentional: any Deezer failure (timeout/network/parse) → no preview, fall through
        catch (Exception)
        {
            return null;
        }
#pragma warning restore CA1031
    }

    private async Task<string?> FetchSearchPreviewAsync(string relativeUrl, string artist, string title, CancellationToken cancellationToken)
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
            var parsed = JsonSerializer.Deserialize<DeezerSearchResponse>(json);
            return parsed?.Data?
                .FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.Preview)
                                     && PreviewSearchText.IsSameSong(artist, title, t.Artist?.Name, t.Title))?
                .Preview;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031
        catch (Exception)
        {
            return null;
        }
#pragma warning restore CA1031
    }

    private sealed class DeezerTrack
    {
        [JsonPropertyName("preview")]
        public string? Preview { get; init; }

        [JsonPropertyName("title")]
        public string? Title { get; init; }

        [JsonPropertyName("artist")]
        public DeezerArtist? Artist { get; init; }
    }

    private sealed class DeezerArtist
    {
        [JsonPropertyName("name")]
        public string? Name { get; init; }
    }

    private sealed class DeezerSearchResponse
    {
        [JsonPropertyName("data")]
        public DeezerTrack[]? Data { get; init; }
    }
}
