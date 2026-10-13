using System.Collections.Concurrent;

using Application.Common.Interfaces;

using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Services;

/// <summary>
/// Implementation of ICacheService using IMemoryCache.
/// Tracks cache keys to support prefix-based invalidation.
/// </summary>
public sealed class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<string, byte> _keys = new();
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(10);

    public MemoryCacheService(IMemoryCache cache)
    {
        _cache = cache;
    }

    /// <inheritdoc />
    public T? GetValue<T>(string key)
    {
        return _cache.TryGetValue(key, out T? value) ? value : default;
    }

    /// <inheritdoc />
    public void SetValue<T>(string key, T value, TimeSpan? expiration = null)
    {
        var options = new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = expiration ?? DefaultExpiration
        };

        // Register a callback to remove the key from tracking when it expires. Skip Replaced: the
        // callback runs asynchronously and would otherwise untrack the new entry that replaced it,
        // so RemoveByPrefix would miss it.
        options.RegisterPostEvictionCallback((evictedKey, _, reason, _) =>
        {
            if (reason != EvictionReason.Replaced)
            {
                _keys.TryRemove(evictedKey.ToString()!, out _);
            }
        });

        _cache.Set(key, value, options);
        _keys.TryAdd(key, 0);
    }

    /// <inheritdoc />
    public void Remove(string key)
    {
        _cache.Remove(key);
        _keys.TryRemove(key, out _);
    }

    /// <inheritdoc />
    public void RemoveByPrefix(string prefix)
    {
        var keysToRemove = _keys.Keys
            .Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var key in keysToRemove)
        {
            _cache.Remove(key);
            _keys.TryRemove(key, out _);
        }
    }
}