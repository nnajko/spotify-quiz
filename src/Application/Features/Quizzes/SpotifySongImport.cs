using System.Text.RegularExpressions;

using Application.Abstractions.Interfaces;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Quizzes;

/// <summary>Shared Spotify playlist parsing and song import for quiz generation and party mode.</summary>
public static class SpotifySongImport
{
    internal static readonly Regex PlaylistUrlRegex = new(
        @"(?:https?://(?:open|play)\.spotify\.com/(?:intl-[a-z]+/)?playlist/|spotify:playlist:)?([a-zA-Z0-9]{22})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The 22-character playlist id from a Spotify URL, URI or bare id, or null.</summary>
    public static string? ParsePlaylistId(string? playlistUrl)
    {
        if (string.IsNullOrWhiteSpace(playlistUrl))
        {
            return null;
        }

        var match = PlaylistUrlRegex.Match(playlistUrl.Trim());
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>
    /// Returns the songs for the given Spotify track ids, creating the missing ones from Spotify
    /// (with a preview clip from Spotify, or iTunes/Deezer when Spotify has none).
    /// </summary>
    public static async Task<Result<Song[]>> UpsertSongsAsync(
        IApplicationDbContext context,
        ISpotifyApiService spotifyApiService,
        IPreviewLookupService previewLookupService,
        IReadOnlyList<string> spotifyTrackIds,
        CancellationToken cancellationToken)
    {
        var existingSongs = await context.Songs
            .Where(s => spotifyTrackIds.Contains(s.Identifier))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var existingByIdentifier = existingSongs.ToDictionary(s => s.Identifier);

        var newTrackIds = spotifyTrackIds
            .Where(id => !existingByIdentifier.ContainsKey(id))
            .ToList();

        if (newTrackIds.Count > 0)
        {
            var tracksResult = await spotifyApiService
                .GetTracksAsync(newTrackIds)
                .ConfigureAwait(false);

            if (tracksResult.IsFailure)
            {
                return Result.Failure<Song[]>(tracksResult.ApplicationError);
            }

            foreach (var track in tracksResult.Value)
            {
                // Prefer Spotify's own preview_url; fall back to iTunes only when Spotify has none.
                var previewUrl = track.PreviewUrl;
                if (string.IsNullOrEmpty(previewUrl))
                {
                    var previewLookup = await previewLookupService
                        .LookupPreviewUrlAsync(track.Isrc, track.Artist, track.Title, cancellationToken)
                        .ConfigureAwait(false);
                    previewUrl = previewLookup.IsSuccess ? previewLookup.Value : null;
                }

                var song = new Song
                {
                    Title = track.Title,
                    Artist = track.Artist,
                    Identifier = track.Identifier,
                    Album = track.Album,
                    Year = track.Year,
                    IsOriginalReleaseVerified = false,
                    Isrc = track.Isrc,
                    PreviewUrl = previewUrl
                };

                context.Songs.Add(song);
                existingSongs.Add(song);
            }

            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return existingSongs.ToArray();
    }
}
