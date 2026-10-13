using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.Commands;

public sealed record DeleteSongCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteSongCommandHandler(
    IApplicationDbContext context,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<DeleteSongCommand>
{
    public async Task<Result> Handle(DeleteSongCommand command, CancellationToken cancellationToken = default)
    {
        var song = await context.Songs
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (song == null)
        {
            return Result.Failure(SongErrors.NotFound);
        }

        // Check if song is used in any questions
        var hasQuestions = await context.Questions
            .AnyAsync(x => x.SongId == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (hasQuestions)
        {
            return Result.Failure(new ApplicationError("Song.InUse", "Cannot delete song that is referenced by questions."));
        }

        context.Songs.Remove(song);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Cached quizzes embed song data (title, artist, preview URL)
        cacheInvalidation.InvalidateAllQuizzes();

        return Result.Success();
    }
}