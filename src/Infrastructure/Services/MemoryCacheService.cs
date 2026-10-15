using System.Collections.Concurrent;

using Application.Common.Interfaces;

using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Services;

/// <summary>
/// Implementation of ICacheService on its own bounded MemoryCache (not the shared IMemoryCache, so a
/// size limit here can't break framework code that sets entries without a size).
/// Tracks cache keys to support prefix-based invalidation.
/// </summary>
public sealed class MemoryCacheService : ICacheService, IDisposable
{
    /// <summary>Max number of entries; each entry counts as 1. Least recently used entries go first.</summary>
    internal const long EntryLimit = 20_000;

    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = EntryLimit, CompactionPercentage = 0.2 });
    private readonly ConcurrentDictionary<string, byte> _keys = new();
    private static readonly TimeSpan DefaultExpiration = TimeSpan.FromMinutes(10);

    public void Dispose() => _cache.Dispose();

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
            AbsoluteExpirationRelativeToNow = expiration ?? DefaultExpiration,
            Size = 1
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