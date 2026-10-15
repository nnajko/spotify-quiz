using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.Commands;

/// <summary>Starts the song year re-check job (or attaches to a running one) and returns its status.</summary>
public sealed record RecheckSongYearsCommand : ICommand<BackfillStatusDto>;

internal sealed class RecheckSongYearsCommandHandler(
    IJobTrigger jobTrigger,
    ISongYearRecheckStatusService statusService,
    ICurrentUser currentUser
) : ICommandHandler<RecheckSongYearsCommand, BackfillStatusDto>
{
    public async Task<Result<BackfillStatusDto>> Handle(RecheckSongYearsCommand command, CancellationToken cancellationToken = default)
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

        await jobTrigger.TriggerRecheckSongYearsJob().ConfigureAwait(false);

        return statusService.GetStatus();
    }
}
