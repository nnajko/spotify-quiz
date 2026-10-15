using Application.Common.Interfaces;

using Infrastructure.Options;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Services.Cdn;

/// <summary>How long the worker gathers requests before purging, and when it purges again.</summary>
/// <param name="CoalesceWindow">Requests arriving within this window are merged into one purge.</param>
/// <param name="RepeatDelay">
/// When the same URLs are purged a second time. The SvelteKit server keeps anonymous API responses
/// in memory for up to 60 seconds, so a page re-rendered right after the first purge can still be
/// built from the old data and land back in Cloudflare's cache. Purging again after that window
/// guarantees the edge ends up with fresh HTML.
/// </param>
internal sealed record CdnPurgeTimings(TimeSpan CoalesceWindow, TimeSpan RepeatDelay)
{
    public static CdnPurgeTimings Default { get; } = new(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(70));
}

/// <summary>
/// Reads queued purge requests, merges everything that arrives within a short window (deduping
/// URLs, or purging the whole zone if any request asked for it), resolves owners' usernames for
/// their profile pages, sends the purge, and schedules the same purge once more after
/// <see cref="CdnPurgeTimings.RepeatDelay"/>. Logs once and stops when Cloudflare isn't configured.
/// </summary>
internal sealed partial class CloudflareCachePurgeWorker(
    CdnPurgeQueue queue,
    CloudflarePurgeClient client,
    CdnPurgeUrls urls,
    IServiceScopeFactory scopeFactory,
    IOptions<CloudflareOptions> options,
    CdnPurgeTimings timings,
    TimeProvider timeProvider,
    ILogger<CloudflareCachePurgeWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsEnabled)
        {
            LogDisabled(logger);
            return;
        }

        LogEnabled(logger, options.Value.SiteUrl);

        try
        {
            while (await queue.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
            {
                await Task.Delay(timings.CoalesceWindow, timeProvider, stoppingToken).ConfigureAwait(false);

                try
                {
                    await ProcessPendingAsync(stoppingToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
#pragma warning disable CA1031 // Catch general exception – an unexpected error must not stop the worker (or the host).
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    LogBatchFailed(logger, ex);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down; anything still queued stays cached until it expires.
        }
    }

    /// <summary>Drains the queue and sends one merged purge. Internal for tests.</summary>
    internal async Task ProcessPendingAsync(CancellationToken cancellationToken)
    {
        PurgeBatch batch = new();
        while (queue.Reader.TryRead(out CdnPurgeRequest? request))
        {
            batch.Add(request);
        }

        if (batch.IsEmpty)
        {
            return;
        }

        if (!batch.Everything && batch.OwnerIds.Count > 0)
        {
            IReadOnlyList<string> profileUrls = await ResolveProfileUrlsAsync(batch.OwnerIds, cancellationToken).ConfigureAwait(false);
            batch.AddResolvedProfiles(profileUrls);
        }

        if (batch.Everything)
        {
            await client.PurgeEverythingAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await client.PurgeUrlsAsync(batch.Urls, cancellationToken).ConfigureAwait(false);
        }

        if (batch.CreateRepeat() is { } repeat)
        {
            _ = RepeatLaterAsync(repeat, cancellationToken);
        }
    }

    private async Task RepeatLaterAsync(CdnPurgeRequest repeat, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(timings.RepeatDelay, timeProvider, cancellationToken).ConfigureAwait(false);
            queue.Enqueue(repeat);
        }
        catch (OperationCanceledException)
        {
            // Shutting down.
        }
    }

    private async Task<IReadOnlyList<string>> ResolveProfileUrlsAsync(IReadOnlyCollection<Guid> ownerIds, CancellationToken cancellationToken)
    {
        try
        {
            using IServiceScope scope = scopeFactory.CreateScope();
            IApplicationDbContext context = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
            List<string?> usernames = await context.Users
                .AsNoTracking()
                .Where(u => ownerIds.Contains(u.Id) && u.Username != null)
                .Select(u => u.Username)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            return [.. urls.ForProfiles(usernames)];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Catch general exception – the page purges still go out without the profiles.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogProfileLookupFailed(logger, ex);
            return [];
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Cloudflare cache purging is disabled (Cloudflare:ZoneId / Cloudflare:ApiToken not set)")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Cloudflare cache purging is enabled for {SiteUrl}")]
    private static partial void LogEnabled(ILogger logger, string siteUrl);

    [LoggerMessage(Level = LogLevel.Error, Message = "Unexpected error while purging the Cloudflare cache")]
    private static partial void LogBatchFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not look up usernames for profile purges")]
    private static partial void LogProfileLookupFailed(ILogger logger, Exception exception);

    /// <summary>Merged requests from one coalescing window.</summary>
    private sealed class PurgeBatch
    {
        private readonly HashSet<string> _urls = new(StringComparer.Ordinal);
        private readonly HashSet<string> _repeatUrls = new(StringComparer.Ordinal);
        private readonly HashSet<Guid> _ownerIds = [];
        private bool _repeatEverything;

        public bool Everything { get; private set; }

        public IReadOnlyCollection<string> Urls => _urls;

        public HashSet<Guid> OwnerIds => _ownerIds;

        public bool IsEmpty => !Everything && _urls.Count == 0 && _ownerIds.Count == 0;

        public void Add(CdnPurgeRequest request)
        {
            Everything |= request.Everything;
            _urls.UnionWith(request.Urls);
            _ownerIds.UnionWith(request.OwnerIds);

            // Only first purges are repeated; a repeat that lands in the same window rides along.
            if (!request.IsRepeat)
            {
                _repeatEverything |= request.Everything;
                _repeatUrls.UnionWith(request.Urls);
            }
        }

        /// <summary>Profile URLs looked up from owner ids are part of the repeat as well.</summary>
        public void AddResolvedProfiles(IEnumerable<string> profileUrls)
        {
            foreach (string url in profileUrls)
            {
                _urls.Add(url);
                _repeatUrls.Add(url);
            }
        }

        public CdnPurgeRequest? CreateRepeat()
        {
            if (_repeatEverything)
            {
                return new CdnPurgeRequest([], [], Everything: true, IsRepeat: true);
            }

            return _repeatUrls.Count > 0
                ? new CdnPurgeRequest([.. _repeatUrls], [], Everything: false, IsRepeat: true)
                : null;
        }
    }
}
