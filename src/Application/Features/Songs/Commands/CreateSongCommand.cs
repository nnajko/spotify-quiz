using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.Commands;

public sealed record CreateSongCommand : ICommand<SongDto>
{
    public required string Identifier { get; init; }
}

internal sealed class CreateSongCommandHandler(
    IApplicationDbContext context,
    ISpotifyApiService spotifyApiService,
    IPreviewLookupService previewLookupService
) : ICommandHandler<CreateSongCommand, SongDto>
{
    public async Task<Result<SongDto>> Handle(CreateSongCommand command,
        CancellationToken cancellationToken = default)
    {
        var existing = await context.Songs.AsNoTracking()
            .AnyAsync(x => x.Identifier == command.Identifier, cancellationToken).ConfigureAwait(false);

        if (existing)
        {
            return Result.Failure<SongDto>(SongErrors.AlreadyExists);
        }

        var spotifyTrack = await spotifyApiService.GetTrackAsync(command.Identifier).ConfigureAwait(false);
        if (spotifyTrack.IsFailure)
        {
            return Result.Failure<SongDto>(SpotifyErrors.TrackNotFound);
        }

        // Prefer Spotify's own preview_url when present; fall back to iTunes lookup.
        var previewUrl = spotifyTrack.Value.PreviewUrl;
        if (string.IsNullOrEmpty(previewUrl))
        {
            var previewLookup = await previewLookupService
                .LookupPreviewUrlAsync(spotifyTrack.Value.Isrc, spotifyTrack.Value.Artist, spotifyTrack.Value.Title, cancellationToken)
                .ConfigureAwait(false);
            previewUrl = previewLookup.IsSuccess ? previewLookup.Value : null;
        }

        var song = new Song
        {
            Title = spotifyTrack.Value.Title,
            Artist = spotifyTrack.Value.Artist,
            Identifier = command.Identifier,
            Album = spotifyTrack.Value.Album,
            Year = spotifyTrack.Value.Year,
            IsOriginalReleaseVerified = false,
            Isrc = spotifyTrack.Value.Isrc,
            PreviewUrl = previewUrl
        };

        context.Songs.Add(song);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new SongDto
        {
            Id = song.Id,
            Identifier = song.Identifier,
            Title = song.Title,
            Artist = song.Artist,
            Album = song.Album,
            Year = song.Year
        };
    }
}