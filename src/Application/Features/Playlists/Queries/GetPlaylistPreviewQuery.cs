using System.Text.RegularExpressions;

using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.DTOs;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Playlists.Queries;

public sealed record GetPlaylistPreviewQuery : IQuery<PlaylistPreviewDto>
{
    public required string Url { get; init; }
}

internal sealed class GetPlaylistPreviewQueryHandler(ISpotifyApiService spotifyApiService)
    : IQueryHandler<GetPlaylistPreviewQuery, PlaylistPreviewDto>
{
    private static readonly Regex PlaylistUrlRegex = new(
        @"(?:https?://(?:open|play)\.spotify\.com/(?:intl-[a-z]+/)?playlist/|spotify:playlist:)?([a-zA-Z0-9]{22})",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public async Task<Result<PlaylistPreviewDto>> Handle(GetPlaylistPreviewQuery query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query.Url))
        {
            return Result.Failure<PlaylistPreviewDto>(SpotifyErrors.InvalidPlaylistUrl);
        }

        var match = PlaylistUrlRegex.Match(query.Url.Trim());
        if (!match.Success)
        {
            return Result.Failure<PlaylistPreviewDto>(SpotifyErrors.InvalidPlaylistUrl);
        }

        var playlistId = match.Groups[1].Value;
        var tracksResult = await spotifyApiService.GetPlaylistTracksAsync(playlistId).ConfigureAwait(false);
        if (tracksResult.IsFailure)
        {
            return Result.Failure<PlaylistPreviewDto>(tracksResult.ApplicationError);
        }

        var tracks = tracksResult.Value
            .Where(t => !string.IsNullOrEmpty(t.Identifier))
            .Select(t => new PlaylistPreviewTrackDto
            {
                Identifier = t.Identifier,
                Title = t.Title,
                Artist = t.Artist
            })
            .ToArray();

        return new PlaylistPreviewDto
        {
            TrackCount = tracks.Length,
            Tracks = tracks
        };
    }
}
