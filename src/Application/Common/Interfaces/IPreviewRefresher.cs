namespace Application.Common.Interfaces;

/// <summary>Looks up new preview links for songs whose stored link has expired or is about to.</summary>
public interface IPreviewRefresher
{
    /// <summary>
    /// For the given songs, refreshes every stored preview link that expires within
    /// <paramref name="validFor"/> and saves it. Returns the current link per song id (null when no
    /// source has a preview any more), so callers holding an older cached copy get the stored link.
    /// Never throws; bounded in time, so a slow provider only means some links stay as they were.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, string?>> RefreshExpiringAsync(
        IReadOnlyCollection<Guid> songIds,
        TimeSpan validFor,
        CancellationToken cancellationToken = default);
}
