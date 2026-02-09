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

    // Cache structure: "key:identifier" -> list of request timestamps
    private static readonly ConcurrentDictionary<string, List<DateTimeOffset>> _requestCache = new();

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

        CleanupOldEntries(windowMinutes);

        var cacheKey = $"{key}:{identifier}";
        var window = TimeSpan.FromMinutes(windowMinutes);

        if (!_requestCache.TryGetValue(cacheKey, out var requests))
        {
            return false;
        }

        int recentRequests;
        lock (requests)
        {
            recentRequests = requests.Count(r => r > DateTimeOffset.UtcNow - window);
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

        var cacheKey = $"{key}:{identifier}";
        var requests = _requestCache.GetOrAdd(cacheKey, _ => []);

        lock (requests)
        {
            requests.Add(DateTimeOffset.UtcNow);
        }
    }

    private static void CleanupOldEntries(int windowMinutes)
    {
        var cutoff = DateTimeOffset.UtcNow - TimeSpan.FromMinutes(windowMinutes * 2); // Keep 2x window for safety

        foreach (var kvp in _requestCache)
        {
            lock (kvp.Value)
            {
                kvp.Value.RemoveAll(r => r < cutoff);
            }

            if (kvp.Value.Count == 0)
            {
                _requestCache.TryRemove(kvp.Key, out _);
            }
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Rate limit exceeded for {Key} by {Identifier}: {RequestCount}/{MaxRequests} requests in {WindowMinutes} minutes")]
    private partial void LogRateLimited(string key, string identifier, int requestCount, int maxRequests, int windowMinutes);
}
