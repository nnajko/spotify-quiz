using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.Commands;

public sealed record BackfillSongPreviewsResult
{
    public required int Processed { get; init; }
    public required int Updated { get; init; }
    public required int NoMatch { get; init; }
    public required int Remaining { get; init; }
}

public sealed record BackfillSongPreviewsCommand : ICommand<BackfillSongPreviewsResult>
{
    public int? BatchSize { get; init; }
}

internal sealed class BackfillSongPreviewsCommandHandler(
    IApplicationDbContext context,
    IPreviewLookupService previewLookupService,
    ICurrentUser currentUser
) : ICommandHandler<BackfillSongPreviewsCommand, BackfillSongPreviewsResult>
{
    private const int DefaultBatchSize = 100;
    private const int MaxBatchSize = 500;

    public async Task<Result<BackfillSongPreviewsResult>> Handle(
        BackfillSongPreviewsCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<BackfillSongPreviewsResult>(UserErrors.NotAuthorized);
        }

        var batchSize = Math.Clamp(command.BatchSize ?? DefaultBatchSize, 1, MaxBatchSize);

        var songs = await context.Songs
            .Where(s => s.PreviewUrl == null)
            .OrderBy(s => s.Id)
            .Take(batchSize)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        var updated = 0;
        var noMatch = 0;

        foreach (var song in songs)
        {
            var lookup = await previewLookupService
                .LookupPreviewUrlAsync(song.Isrc, song.Artist, song.Title, cancellationToken)
                .ConfigureAwait(false);

            if (lookup.IsSuccess && !string.IsNullOrEmpty(lookup.Value))
            {
                song.PreviewUrl = lookup.Value;
                updated++;
            }
            else
            {
                noMatch++;
            }
        }

        if (updated > 0)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        var remaining = await context.Songs
            .CountAsync(s => s.PreviewUrl == null, cancellationToken)
            .ConfigureAwait(false);

        return new BackfillSongPreviewsResult
        {
            Processed = songs.Length,
            Updated = updated,
            NoMatch = noMatch,
            Remaining = remaining
        };
    }
}
