using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.Queries;

public sealed record GetBackfillStatusQuery : IQuery<BackfillStatusDto>;

internal sealed class GetBackfillStatusQueryHandler(
    IBackfillStatusService statusService,
    ICurrentUser currentUser
) : IQueryHandler<GetBackfillStatusQuery, BackfillStatusDto>
{
    public Task<Result<BackfillStatusDto>> Handle(GetBackfillStatusQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Task.FromResult(Result.Failure<BackfillStatusDto>(UserErrors.NotAuthorized));
        }

        return Task.FromResult(Result.Success(statusService.GetStatus()));
    }
}
