using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.Commands;

public sealed record CreateSongCommand : ICommand<Song>
{
    public required string Identifier { get; init; }
}

internal sealed class CreateSongCommandHandler(
    IApplicationDbContext context,
    ISpotifyApiService spotifyApiService
) : ICommandHandler<CreateSongCommand, Song>
{
    public async Task<Result<Song>> Handle(CreateSongCommand command,
        CancellationToken cancellationToken = default)
    {
        var existing = await context.Songs.AsNoTracking()
            .AnyAsync(x => x.Identifier == command.Identifier, cancellationToken).ConfigureAwait(false);

        if (existing)
        {
            return Result.Failure<Song>(SongErrors.AlreadyExists);
        }

        var spotifyTrack = await spotifyApiService.GetTrackAsync(command.Identifier).ConfigureAwait(false);
        if (spotifyTrack.IsFailure)
        {
            return Result.Failure<Song>(SpotifyErrors.TrackNotFound);
        }

        var song = new Song
        {
            Title = spotifyTrack.Value.Title,
            Artist = spotifyTrack.Value.Artist,
            Identifier = command.Identifier,
            Year = spotifyTrack.Value.Year,
            Album = spotifyTrack.Value.Album,
        };

        context.Songs.Add(song);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return song;
    }
}