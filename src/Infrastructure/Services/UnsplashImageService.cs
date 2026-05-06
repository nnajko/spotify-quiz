using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

using Application.Common.Interfaces;

using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

internal sealed partial class UnsplashImageService(
    HttpClient httpClient,
    ILogger<UnsplashImageService> logger
) : IImageSearchService
{
    /// <summary>
    /// Fallback search terms used when the primary query returns no results.
    /// These are English music-related terms that reliably return landscape photos on Unsplash.
    /// </summary>
    private static readonly string[] FallbackSearchTerms =
    [
        "music concert",
        "vinyl records",
        "guitar music",
        "headphones music",
        "music festival crowd",
        "DJ turntable",
        "piano keys",
        "live music stage",
        "music studio",
        "neon music"
    ];

    public async Task<CoverImageResult?> SearchCoverImageAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        try
        {
            // Try the original query first
            var result = await SearchUnsplashAsync(query, cancellationToken).ConfigureAwait(false);
            if (result is not null)
            {
                LogCoverImageFound(logger, query, result.Author);
                return result;
            }

            // Fallback: pick a random music-related term
            var fallbackTerm = FallbackSearchTerms[RandomNumberGenerator.GetInt32(FallbackSearchTerms.Length)];
            LogFallbackSearch(logger, query, fallbackTerm);

            result = await SearchUnsplashAsync(fallbackTerm, cancellationToken).ConfigureAwait(false);
            if (result is not null)
            {
                LogCoverImageFound(logger, fallbackTerm, result.Author);
                return result;
            }

            LogNoResults(logger, fallbackTerm);
            return null;
        }
        catch (HttpRequestException ex)
        {
            LogSearchFailed(logger, query, ex);
            return null;
        }
        catch (TaskCanceledException ex)
        {
            LogSearchFailed(logger, query, ex);
            return null;
        }
    }

    private async Task<CoverImageResult?> SearchUnsplashAsync(
        string query,
        CancellationToken cancellationToken)
    {
        var encodedQuery = Uri.EscapeDataString(query);
        var requestUri = $"search/photos?query={encodedQuery}&orientation=landscape&per_page=1&content_filter=high";

        var response = await httpClient
            .GetFromJsonAsync<UnsplashSearchResponse>(requestUri, cancellationToken)
            .ConfigureAwait(false);

        var firstResult = response?.Results is { Count: > 0 } results ? results[0] : null;
        if (firstResult is null)
        {
            return null;
        }

        // Trigger download event as required by Unsplash API guidelines.
        // This notifies Unsplash that the photo is being used, which credits the photographer.
        await TriggerDownloadAsync(firstResult.Links.DownloadLocation, cancellationToken).ConfigureAwait(false);

        return new CoverImageResult(
            Url: firstResult.Urls.Regular,
            ThumbUrl: firstResult.Urls.Small,
            Author: firstResult.User.Name,
            AuthorUrl: firstResult.User.Links.Html
        );
    }

    /// <summary>
    /// Triggers the Unsplash download endpoint to comply with API guidelines.
    /// This is a best-effort call — failures are logged but do not prevent photo usage.
    /// </summary>
    private async Task TriggerDownloadAsync(string downloadLocation, CancellationToken cancellationToken)
    {
        try
        {
            await httpClient.GetAsync(new Uri(downloadLocation), cancellationToken).ConfigureAwait(false);
            LogDownloadTriggered(logger, downloadLocation);
        }
        catch (HttpRequestException ex)
        {
            LogDownloadTriggerFailed(logger, downloadLocation, ex);
        }
        catch (TaskCanceledException ex)
        {
            LogDownloadTriggerFailed(logger, downloadLocation, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Triggered Unsplash download event: {downloadLocation}")]
    private static partial void LogDownloadTriggered(ILogger logger, string downloadLocation);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to trigger Unsplash download event: {downloadLocation}")]
    private static partial void LogDownloadTriggerFailed(ILogger logger, string downloadLocation, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Cover image found for query '{query}' by photographer {photographer}")]
    private static partial void LogCoverImageFound(ILogger logger, string query, string photographer);

    [LoggerMessage(Level = LogLevel.Information, Message = "No Unsplash results for '{query}', trying fallback term '{fallbackTerm}'")]
    private static partial void LogFallbackSearch(ILogger logger, string query, string fallbackTerm);

    [LoggerMessage(Level = LogLevel.Information, Message = "Unsplash search returned no results for query: {query}")]
    private static partial void LogNoResults(ILogger logger, string query);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Unsplash image search failed for query: {query}")]
    private static partial void LogSearchFailed(ILogger logger, string query, Exception exception);

    // Unsplash API response models (internal to this service)

    private sealed record UnsplashSearchResponse
    {
        [JsonPropertyName("results")]
        public IReadOnlyList<UnsplashPhoto>? Results { get; init; }
    }

    private sealed record UnsplashPhoto
    {
        [JsonPropertyName("urls")]
        public required UnsplashUrls Urls { get; init; }

        [JsonPropertyName("user")]
        public required UnsplashUser User { get; init; }

        [JsonPropertyName("links")]
        public required UnsplashPhotoLinks Links { get; init; }
    }

    private sealed record UnsplashPhotoLinks
    {
        [JsonPropertyName("download_location")]
        public required string DownloadLocation { get; init; }
    }

    private sealed record UnsplashUrls
    {
        [JsonPropertyName("regular")]
        public required string Regular { get; init; }

        [JsonPropertyName("small")]
        public required string Small { get; init; }
    }

    private sealed record UnsplashUser
    {
        [JsonPropertyName("name")]
        public required string Name { get; init; }

        [JsonPropertyName("links")]
        public required UnsplashUserLinks Links { get; init; }
    }

    private sealed record UnsplashUserLinks
    {
        [JsonPropertyName("html")]
        public required string Html { get; init; }
    }
}