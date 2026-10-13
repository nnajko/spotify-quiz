using System.Collections.Concurrent;

using Application.Common.Interfaces;

using Microsoft.Extensions.Logging;

namespace Infrastructure.Services;

/// <summary>
/// In-memory rate limiting service.
/// For production with multiple instances, consider using Redis-based rate limiting.
/// </summary>
public sealed partial class RateLimitService : IRateLimitService
{
    private readonly ILogger<RateLimitService> _logger;

    // Cache structure: "key:identifier" -> request timestamps for that key
    private static readonly ConcurrentDictionary<string, Bucket> _requestCache = new();

    // Window used to prune a bucket that has been recorded to but never checked
    private static readonly TimeSpan DefaultWindow = TimeSpan.FromHours(1);
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromMinutes(1);
    private static long _lastCleanupTicks;

    public RateLimitService(ILogger<RateLimitService> logger)
    {
        _logger = logger;
    }

    public bool IsRateLimited(string key, string identifier, int maxRequests, int windowMinutes)
    {
        if (string.IsNullOrEmpty(identifier))
        {
            return false;
        }

        CleanupOldEntries();

        var cacheKey = $"{key}:{identifier}";
        var window = TimeSpan.FromMinutes(windowMinutes);

        if (!_requestCache.TryGetValue(cacheKey, out var bucket))
        {
            return false;
        }

        int recentRequests;
        lock (bucket)
        {
            bucket.Window = window;
            recentRequests = bucket.CountSince(DateTimeOffset.UtcNow - window);
        }

        if (recentRequests >= maxRequests)
        {
            LogRateLimited(key, identifier, recentRequests, maxRequests, windowMinutes);
            return true;
        }

        return false;
    }

    public void RecordRequest(string key, string identifier)
    {
        if (string.IsNullOrEmpty(identifier))
        {
            return;
        }

        WithLiveBucket($"{key}:{identifier}", bucket =>
        {
            bucket.Timestamps.Add(DateTimeOffset.UtcNow);
            return true;
        });
    }

    public bool TryAcquire(string key, string identifier, int maxRequests, int windowMinutes)
    {
        if (string.IsNullOrEmpty(identifier))
        {
            return true;
        }

        CleanupOldEntries();

        var window = TimeSpan.FromMinutes(windowMinutes);
        var recentRequests = 0;

        // Check and record under one lock so concurrent requests can't all pass the check
        var acquired = WithLiveBucket($"{key}:{identifier}", bucket =>
        {
            var now = DateTimeOffset.UtcNow;
            bucket.Window = window;
            recentRequests = bucket.CountSince(now - window);
            if (recentRequests >= maxRequests)
            {
                return false;
            }

            bucket.Timestamps.Add(now);
            return true;
        });

        if (!acquired)
        {
            LogRateLimited(key, identifier, recentRequests, maxRequests, windowMinutes);
        }

        return acquired;
    }

    /// <summary>
    /// Runs <paramref name="action"/> under the bucket's lock, retrying if cleanup removed the
    /// bucket between lookup and lock (otherwise the write would land in a discarded bucket).
    /// </summary>
    private static bool WithLiveBucket(string cacheKey, Func<Bucket, bool> action)
    {
        while (true)
        {
            var bucket = _requestCache.GetOrAdd(cacheKey, _ => new Bucket());
            lock (bucket)
            {
                if (!bucket.IsRemoved)
                {
                    return action(bucket);
                }
            }
        }
    }

    private static void CleanupOldEntries()
    {
        // Scanning every bucket on every request is wasteful; once a minute is plenty
        var nowTicks = DateTimeOffset.UtcNow.UtcTicks;
        var lastTicks = Interlocked.Read(ref _lastCleanupTicks);
        if (nowTicks - lastTicks < CleanupInterval.Ticks
            || Interlocked.CompareExchange(ref _lastCleanupTicks, nowTicks, lastTicks) != lastTicks)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var kvp in _requestCache)
        {
            var bucket = kvp.Value;
            lock (bucket)
            {
                // Prune with the bucket's own window, not the caller's: keys use different
                // windows (e.g. 15 minutes for login, 60 for forgot-password)
                var cutoff = now - bucket.Window;
                bucket.Timestamps.RemoveAll(r => r < cutoff);

                if (bucket.Timestamps.Count == 0)
                {
                    bucket.IsRemoved = true;
                    _requestCache.TryRemove(kvp);
                }
            }
        }
    }

    private sealed class Bucket
    {
        public List<DateTimeOffset> Timestamps { get; } = [];
        public TimeSpan Window { get; set; } = DefaultWindow;
        public bool IsRemoved { get; set; }

        public int CountSince(DateTimeOffset cutoff) => Timestamps.Count(r => r > cutoff);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Rate limit exceeded for {Key} by {Identifier}: {RequestCount}/{MaxRequests} requests in {WindowMinutes} minutes")]
    private partial void LogRateLimited(string key, string identifier, int requestCount, int maxRequests, int windowMinutes);
}
