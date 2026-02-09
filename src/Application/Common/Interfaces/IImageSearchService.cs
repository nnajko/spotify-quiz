namespace Application.Common.Interfaces;

/// <summary>
/// Result of a cover image search (e.g. from Unsplash).
/// </summary>
public sealed record CoverImageResult(
    string Url,
    string ThumbUrl,
    string Author,
    string AuthorUrl
);

/// <summary>
/// Searches for cover images from an external image service.
/// </summary>
public interface IImageSearchService
{
    /// <summary>
    /// Searches for a landscape cover image matching the given query.
    /// Returns null if no image is found or if the service is unavailable.
    /// </summary>
    Task<CoverImageResult?> SearchCoverImageAsync(string query, CancellationToken cancellationToken = default);
}
