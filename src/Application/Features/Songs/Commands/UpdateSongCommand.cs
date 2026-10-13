using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.Commands;

public sealed record UpdateSongCommand : ICommand<SongDto>
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required string Album { get; init; }
    public required int Year { get; init; }
    /// <summary>
    /// Admin override for the preview URL. Pass null/empty to clear the override (the song reverts
    /// to whatever the iTunes/Spotify backfill produced — or no preview if neither has one).
    /// </summary>
    public string? PreviewUrl { get; init; }
}

internal sealed class UpdateSongCommandHandler(
    IApplicationDbContext context,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<UpdateSongCommand, SongDto>
{
    public async Task<Result<SongDto>> Handle(UpdateSongCommand command, CancellationToken cancellationToken = default)
    {
        var song = await context.Songs
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (song == null)
        {
            return Result.Failure<SongDto>(SongErrors.NotFound);
        }

        var trimmedPreview = command.PreviewUrl?.Trim();
        var normalizedPreview = string.IsNullOrEmpty(trimmedPreview) ? null : trimmedPreview;

        var entry = context.Songs.Entry(song);
        entry.CurrentValues.SetValues(new
        {
            Title = command.Title,
            Artist = command.Artist,
            Album = command.Album,
            Year = command.Year,
            PreviewUrl = normalizedPreview
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Cached quizzes embed song data (title, artist, preview URL)
        cacheInvalidation.InvalidateAllQuizzes();

        return new SongDto
        {
            Id = song.Id,
            Identifier = song.Identifier,
            Title = command.Title,
            Artist = command.Artist,
            Album = command.Album,
            Year = command.Year,
            PreviewUrl = normalizedPreview
        };
    }
}
