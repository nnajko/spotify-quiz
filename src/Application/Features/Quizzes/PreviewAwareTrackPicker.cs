using System.Security.Cryptography;

using Application.Common.Interfaces;
using Application.Common.Models;

using Microsoft.EntityFrameworkCore;

namespace Application.Features.Quizzes;

/// <summary>
/// Picks a random subset of playlist tracks, preferring tracks that have a 30-second preview.
/// It only checks a buffer of 1.5× the requested count (preview lookups are rate limited, so the
/// whole playlist is never looked up), fills the pick with tracks that have a preview first and
/// uses tracks without one only to reach the count. If the lookups take too long it falls back
/// to a plain random pick.
/// </summary>
internal sealed class PreviewAwareTrackPicker(
    IApplicationDbContext context,
    IPreviewLookupService previewLookupService)
{
    internal const double BufferFactor = 1.5;
    internal const int MaxParallelLookups = 4;
    internal static readonly TimeSpan DefaultLookupTimeout = TimeSpan.FromSeconds(15);

    /// <summary>Overall time budget for the preview lookups; settable for tests.</summary>
    internal TimeSpan LookupTimeout { get; init; } = DefaultLookupTimeout;

    public async Task<IReadOnlyList<Track>> PickAsync(
        IReadOnlyList<Track> candidates,
        int count,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candidates);

        var distinct = candidates
            .Where(t => !string.IsNullOrEmpty(t.Identifier))
            .DistinctBy(t => t.Identifier, StringComparer.Ordinal)
            .ToArray();

        if (count <= 0)
        {
            return [];
        }

        // Nothing to choose between: every track goes into the quiz anyway.
        if (distinct.Length <= count)
        {
            return distinct;
        }

        var shuffled = Shuffle(distinct);
        var bufferSize = Math.Min(shuffled.Length, (int)Math.Ceiling(count * BufferFactor));
        var buffer = shuffled[..bufferSize];

        HashSet<string> withPreview;
        try
        {
            withPreview = await FindTracksWithPreviewAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Lookups took too long: keep generation responsive with the plain random pick.
            return shuffled[..count];
        }

        return [.. buffer
            .Where(t => withPreview.Contains(t.Identifier))
            .Concat(buffer.Where(t => !withPreview.Contains(t.Identifier)))
            .Take(count)];
    }

    /// <summary>
    /// Returns the identifiers of tracks that have a preview: Spotify's own preview_url first,
    /// then a stored song with a preview, and only then the (cached) lookup service.
    /// </summary>
    private async Task<HashSet<string>> FindTracksWithPreviewAsync(Track[] tracks, CancellationToken cancellationToken)
    {
        var withPreview = new HashSet<string>(
            tracks.Where(t => !string.IsNullOrEmpty(t.PreviewUrl)).Select(t => t.Identifier),
            StringComparer.Ordinal);

        var unknownIds = tracks.Select(t => t.Identifier).Where(id => !withPreview.Contains(id)).ToList();
        if (unknownIds.Count > 0)
        {
            var stored = await context.Songs
                .Where(s => unknownIds.Contains(s.Identifier) && s.PreviewUrl != null)
                .Select(s => s.Identifier)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            withPreview.UnionWith(stored);
        }

        var toLookUp = tracks.Where(t => !withPreview.Contains(t.Identifier)).ToArray();
        if (toLookUp.Length == 0)
        {
            return withPreview;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(LookupTimeout);

        var found = new System.Collections.Concurrent.ConcurrentBag<string>();
        await Parallel.ForEachAsync(
            toLookUp,
            new ParallelOptions { MaxDegreeOfParallelism = MaxParallelLookups, CancellationToken = timeout.Token },
            async (track, ct) =>
            {
                var result = await previewLookupService
                    .LookupPreviewUrlAsync(track.Isrc, track.Artist, track.Title, ct)
                    .ConfigureAwait(false);
                if (result.IsSuccess && !string.IsNullOrEmpty(result.Value))
                {
                    found.Add(track.Identifier);
                }
            }).ConfigureAwait(false);

        withPreview.UnionWith(found);
        return withPreview;
    }

    private static Track[] Shuffle(Track[] source)
    {
        var copy = (Track[])source.Clone();
        for (var i = copy.Length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (copy[i], copy[j]) = (copy[j], copy[i]);
        }
        return copy;
    }
}
