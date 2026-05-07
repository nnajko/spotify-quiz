using Application.Common.Interfaces;

using Microsoft.Extensions.Logging;

using SharedKernel;

namespace Infrastructure.Services.Previews;

/// <summary>
/// Tries each registered preview source in order and returns the first hit. Allows callers
/// to remain unaware of which provider answered (iTunes, Deezer, ...) and makes adding
/// future providers a one-line DI registration.
/// </summary>
internal sealed partial class CompositePreviewLookupService(
    IEnumerable<IPreviewSource> sources,
    ILogger<CompositePreviewLookupService> logger
) : IPreviewLookupService
{
    public async Task<Result<string?>> LookupPreviewUrlAsync(string? isrc, string artist, string title, CancellationToken cancellationToken = default)
    {
        foreach (var source in sources)
        {
            var hit = await source.LookupAsync(isrc, artist, title, cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(hit))
            {
                LogHit(logger, source.Name, artist, title);
                return Result.Success<string?>(hit);
            }
        }

        LogMiss(logger, artist, title);
        return Result.Success<string?>(null);
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Preview hit from {source}: {artist} - {title}")]
    private static partial void LogHit(ILogger logger, string source, string artist, string title);

    [LoggerMessage(Level = LogLevel.Debug, Message = "No preview found in any source: {artist} - {title}")]
    private static partial void LogMiss(ILogger logger, string artist, string title);
}
