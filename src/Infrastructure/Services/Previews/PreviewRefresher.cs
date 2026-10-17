using Application.Common.Interfaces;
using Application.Common.Previews;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Services.Previews;

/// <summary>
/// Re-resolves expiring preview links (Deezer's signed links) through the normal preview sources
/// (iTunes first, whose links don't expire) and stores the result on the song.
/// </summary>
internal sealed partial class PreviewRefresher(
    IApplicationDbContext context,
    IPreviewLookupService previewLookup,
    TimeProvider timeProvider,
    ILogger<PreviewRefresher> logger
) : IPreviewRefresher
{
    /// <summary>At most this many lookups per call, and this much time in total.</summary>
    private const int MaxLookups = 40;
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(8);

    public async Task<IReadOnlyDictionary<Guid, string?>> RefreshExpiringAsync(
        IReadOnlyCollection<Guid> songIds,
        TimeSpan validFor,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<Guid, string?>();
        if (songIds.Count == 0)
        {
            return result;
        }

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(Budget);
        var now = timeProvider.GetUtcNow();

        try
        {
            var songs = await context.Songs
                .Where(s => songIds.Contains(s.Id) && s.PreviewUrl != null)
                .ToListAsync(budget.Token)
                .ConfigureAwait(false);

            // A cached quiz may still carry a link another game already refreshed: hand back the
            // stored link for those songs too.
            foreach (var song in songs.Where(s => !PreviewUrlExpiry.NeedsRefresh(s.PreviewUrl, now, validFor)))
            {
                result[song.Id] = song.PreviewUrl;
            }

            var refreshed = 0;
            foreach (var song in songs.Where(s => PreviewUrlExpiry.NeedsRefresh(s.PreviewUrl, now, validFor)).Take(MaxLookups))
            {
                var lookup = await previewLookup
                    .LookupPreviewUrlAsync(song.Isrc, song.Artist, song.Title, budget.Token)
                    .ConfigureAwait(false);
                var fresh = lookup.IsSuccess ? lookup.Value : song.PreviewUrl;

                // A source that hands back the same expired link is no better than nothing
                if (PreviewUrlExpiry.NeedsRefresh(fresh, now, TimeSpan.Zero))
                {
                    fresh = null;
                }

                song.PreviewUrl = fresh;
                result[song.Id] = fresh;
                refreshed++;
            }

            if (refreshed > 0)
            {
                await context.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
                var missing = result.Count(r => r.Value is null);
                LogRefreshed(refreshed, missing);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogBudgetExceeded(result.Count);
        }
#pragma warning disable CA1031 // A failed refresh must never stop a game from starting
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogRefreshFailed(ex);
        }

        return result;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Refreshed {Count} expiring preview links ({Missing} without a preview now)")]
    private partial void LogRefreshed(int count, int missing);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Preview refresh ran out of time after {Count} songs")]
    private partial void LogBudgetExceeded(int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Preview refresh failed")]
    private partial void LogRefreshFailed(Exception exception);
}
