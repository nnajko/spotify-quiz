using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.Commands;

/// <summary>
/// Triggers the song-preview backfill Quartz job. Returns the current status
/// (whether this call started a new run or attached to one already in progress).
/// </summary>
public sealed record BackfillSongPreviewsCommand : ICommand<BackfillStatusDto>;

internal sealed class BackfillSongPreviewsCommandHandler(
    IJobTrigger jobTrigger,
    IBackfillStatusService statusService,
    ICurrentUser currentUser
) : ICommandHandler<BackfillSongPreviewsCommand, BackfillStatusDto>
{
    public async Task<Result<BackfillStatusDto>> Handle(BackfillSongPreviewsCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<BackfillStatusDto>(UserErrors.NotAuthorized);
        }

        var current = statusService.GetStatus();
        if (current.State == BackfillState.Running)
        {
            return current;
        }

        await jobTrigger.TriggerBackfillSongPreviewsJob().ConfigureAwait(false);

        return statusService.GetStatus();
    }
}
