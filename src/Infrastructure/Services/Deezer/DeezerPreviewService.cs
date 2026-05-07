using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

using Application.Common.Constants;
using Application.Common.Interfaces;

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
        if (cached is not null)
        {
            return cached.Length == 0 ? null : cached;
        }

        // Deezer ISRC endpoint returns a single track object directly, not a search wrapper.
        var url = $"track/isrc:{Uri.EscapeDataString(isrc)}";
        var preview = await FetchTrackPreviewAsync(url, cancellationToken).ConfigureAwait(false);
        cacheService.SetValue(cacheKey, preview ?? string.Empty, CacheDuration);
        return preview;
    }

    private async Task<string?> LookupByQueryAsync(string artist, string title, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeys.DeezerPreviewByQuery(artist, title);
        var cached = cacheService.GetValue<string?>(cacheKey);
        if (cached is not null)
        {
            return cached.Length == 0 ? null : cached;
        }

        // Use Deezer's structured search syntax for better matching.
        var query = $"artist:\"{artist}\" track:\"{title}\"";
        var url = $"search?q={Uri.EscapeDataString(query)}&limit=1";
        var preview = await FetchSearchPreviewAsync(url, cancellationToken).ConfigureAwait(false);
        cacheService.SetValue(cacheKey, preview ?? string.Empty, CacheDuration);
        return preview;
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

    private async Task<string?> FetchSearchPreviewAsync(string relativeUrl, CancellationToken cancellationToken)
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
            return parsed?.Data?.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.Preview))?.Preview;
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
    }

    private sealed class DeezerSearchResponse
    {
        [JsonPropertyName("data")]
        public DeezerTrack[]? Data { get; init; }
    }
}
