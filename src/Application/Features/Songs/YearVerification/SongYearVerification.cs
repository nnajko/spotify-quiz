using Application.Common.Models;

using Domain.Entities;

namespace Application.Features.Songs.YearVerification;

/// <summary>
/// Applies the AI's original-release lookup to a song and decides whether its year can be trusted
/// for "Gissa året". Spotify's album year is often a remaster or compilation, so a year only counts
/// as reliable when the AI is highly confident and its year isn't later than the year we had.
/// </summary>
public static class SongYearVerification
{
    public const string HighConfidence = "high";

    /// <summary>Apply a lookup result (null when the AI returned nothing usable for this song).</summary>
    public static void Apply(Song song, BatchSongInformationItem? info, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(song);

        var previousYear = song.Year;
        var validYear = info is not null && info.ReleaseDate >= 1900 && info.ReleaseDate <= nowUtc.Year;

        if (validYear)
        {
            song.Album = info!.Album;
            song.Year = info.ReleaseDate;
        }

        song.IsYearReliable = validYear
            && string.Equals(info!.Confidence?.Trim(), HighConfidence, StringComparison.OrdinalIgnoreCase)
            // An original release can't be later than the album year Spotify (or an earlier check) gave.
            && (previousYear <= 0 || info.ReleaseDate <= previousYear);

        song.IsOriginalReleaseVerified = true;
        song.YearCheckedOnUtc = nowUtc;
    }

    /// <summary>The lookup failed as a whole: mark the song processed but leave it for a later re-check.</summary>
    public static void MarkLookupFailed(Song song)
    {
        ArgumentNullException.ThrowIfNull(song);

        song.IsOriginalReleaseVerified = true;
        song.IsYearReliable = false;
        song.YearCheckedOnUtc = null;
    }

    /// <summary>Build an id lookup from an AI response; the ids come from the model, so skip bad ones.</summary>
    public static Dictionary<Guid, BatchSongInformationItem> ToLookup(IEnumerable<BatchSongInformationItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var lookup = new Dictionary<Guid, BatchSongInformationItem>();
        foreach (var item in items)
        {
            if (Guid.TryParse(item.Id, out var id))
            {
                lookup.TryAdd(id, item);
            }
        }

        return lookup;
    }
}
