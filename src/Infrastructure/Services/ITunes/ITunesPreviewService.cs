using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;

using Application.Common.Constants;
using Application.Common.Interfaces;

using SharedKernel;

namespace Infrastructure.Services.ITunes;

internal sealed class ITunesPreviewService(HttpClient httpClient, ICacheService cacheService) : IPreviewLookupService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromDays(30);

    public async Task<Result<string?>> LookupPreviewUrlAsync(string? isrc, string artist, string title, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(isrc))
        {
            var byIsrc = await LookupByIsrcAsync(isrc, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(byIsrc))
            {
                return Result.Success<string?>(byIsrc);
            }
        }

        var byQuery = await LookupByQueryAsync(artist, title, cancellationToken).ConfigureAwait(false);
        return Result.Success<string?>(byQuery);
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
        var cacheKey = CacheKeys.ITunesPreviewByQuery(artist, title);
        var cached = cacheService.GetValue<string?>(cacheKey);
        if (cached is not null)
        {
            return cached.Length == 0 ? null : cached;
        }

        var term = Uri.EscapeDataString($"{artist} {title}");
        var url = $"search?term={term}&entity=song&limit=1";
        var preview = await FetchFirstPreviewAsync(url, cancellationToken).ConfigureAwait(false);
        cacheService.SetValue(cacheKey, preview ?? string.Empty, CacheDuration);
        return preview;
    }

    private async Task<string?> FetchFirstPreviewAsync(string relativeUrl, CancellationToken cancellationToken)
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
            var parsed = JsonSerializer.Deserialize<ITunesSearchResponse>(json);
            return parsed?.Results?.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PreviewUrl))?.PreviewUrl;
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
    }
}
