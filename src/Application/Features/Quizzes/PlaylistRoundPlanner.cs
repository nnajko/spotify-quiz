using System.Security.Cryptography;

namespace Application.Features.Quizzes;

/// <summary>A playlist's distinct track ids in playlist order, with its display name.</summary>
internal sealed record PlaylistTracks(string Title, IReadOnlyList<string> TrackIds);

/// <summary>A planned round: which of the playlist's tracks go into the quiz.</summary>
internal sealed record PlannedRound(string Title, IReadOnlyList<string> TrackIds);

/// <summary>A playlist's tracks after cross-playlist dedupe, and how many of them the quiz takes.</summary>
internal sealed record RoundQuota(string Title, IReadOnlyList<string> TrackIds, int Quota);

/// <summary>
/// Splits a song budget fairly across several playlists for a multi-playlist quiz.
/// </summary>
internal static class PlaylistRoundPlanner
{
    /// <summary>
    /// Dedupes tracks across playlists (a track shared by several playlists stays in the first
    /// one), then gives every playlist an equal share of <paramref name="maxSongs"/>. Playlists
    /// with fewer tracks than their share keep all of them, and the unused budget is shared out
    /// among the others. Within a playlist, tracks are sampled at random.
    /// Returns null when some playlist has no tracks left after deduplication.
    /// </summary>
    public static IReadOnlyList<PlannedRound>? Plan(IReadOnlyList<PlaylistTracks> playlists, int maxSongs)
    {
        var quotas = PlanQuotas(playlists, maxSongs);
        return quotas?
            .Select(q => new PlannedRound(
                q.Title,
                q.TrackIds.Count <= q.Quota ? q.TrackIds : Sample([.. q.TrackIds], q.Quota)))
            .ToList();
    }

    /// <summary>
    /// Same dedupe and fair split as <see cref="Plan"/>, but leaves choosing which tracks to use
    /// to the caller (so it can prefer tracks with previews). Null when some playlist is empty.
    /// </summary>
    public static IReadOnlyList<RoundQuota>? PlanQuotas(IReadOnlyList<PlaylistTracks> playlists, int maxSongs)
    {
        ArgumentNullException.ThrowIfNull(playlists);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var unique = new List<string[]>(playlists.Count);
        foreach (var playlist in playlists)
        {
            var tracks = playlist.TrackIds
                .Where(id => !string.IsNullOrEmpty(id) && seen.Add(id))
                .ToArray();
            if (tracks.Length == 0)
            {
                return null;
            }
            unique.Add(tracks);
        }

        var quotas = AllocateQuotas(unique.Select(t => t.Length).ToArray(), maxSongs);

        return [.. playlists.Select((playlist, i) => new RoundQuota(playlist.Title, unique[i], quotas[i]))];
    }

    /// <summary>
    /// Water-filling: repeatedly split the remaining budget evenly; playlists that can't use
    /// their share take everything they have and drop out, freeing budget for the rest.
    /// Leftover single songs go to the earliest playlists.
    /// </summary>
    internal static int[] AllocateQuotas(int[] available, int budget)
    {
        var quotas = new int[available.Length];
        var open = Enumerable.Range(0, available.Length).ToList();
        var remaining = Math.Max(0, budget);

        while (open.Count > 0 && remaining > 0)
        {
            var share = remaining / open.Count;
            var capped = open.Where(i => available[i] <= share).ToList();
            if (capped.Count == 0)
            {
                var extra = remaining % open.Count;
                for (var k = 0; k < open.Count; k++)
                {
                    quotas[open[k]] = Math.Min(available[open[k]], share + (k < extra ? 1 : 0));
                }
                break;
            }

            foreach (var i in capped)
            {
                quotas[i] = available[i];
                remaining -= available[i];
                open.Remove(i);
            }
        }

        return quotas;
    }

    private static string[] Sample(string[] source, int count)
    {
        // Partial Fisher-Yates over a copy: unbiased sampling without replacement.
        var copy = (string[])source.Clone();
        for (var i = 0; i < count; i++)
        {
            var j = i + RandomNumberGenerator.GetInt32(copy.Length - i);
            (copy[i], copy[j]) = (copy[j], copy[i]);
        }
        return copy[..count];
    }
}
