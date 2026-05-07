namespace Infrastructure.Services.Previews;

/// <summary>
/// One source of 30-second preview clips. Composed by CompositePreviewLookupService into a fallback chain.
/// Implementations should return null on miss, NOT throw.
/// </summary>
internal interface IPreviewSource
{
    /// <summary>Stable name for logging/diagnostics ("itunes", "deezer", ...).</summary>
    string Name { get; }

    Task<string?> LookupAsync(string? isrc, string artist, string title, CancellationToken cancellationToken);
}
