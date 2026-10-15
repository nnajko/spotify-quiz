using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Songs.Queries;

/// <summary>Status of the year re-check job plus how many songs still wait for a check.</summary>
public sealed record GetSongYearRecheckStatusQuery : IQuery<SongYearRecheckStatusDto>;

public sealed record SongYearRecheckStatusDto
{
    public required BackfillStatusDto Job { get; init; }
    public required int PendingSongs { get; init; }
    public required int ReliableSongs { get; init; }
    public required int TotalSongs { get; init; }
}

internal sealed class GetSongYearRecheckStatusQueryHandler(
    IApplicationDbContext context,
    ISongYearRecheckStatusService statusService,
    ICurrentUser currentUser
) : IQueryHandler<GetSongYearRecheckStatusQuery, SongYearRecheckStatusDto>
{
    public async Task<Result<SongYearRecheckStatusDto>> Handle(GetSongYearRecheckStatusQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<SongYearRecheckStatusDto>(UserErrors.NotAuthorized);
        }

        var total = await context.Songs.CountAsync(cancellationToken).ConfigureAwait(false);
        var pending = await context.Songs.CountAsync(s => s.YearCheckedOnUtc == null, cancellationToken).ConfigureAwait(false);
        var reliable = await context.Songs.CountAsync(s => s.IsYearReliable, cancellationToken).ConfigureAwait(false);

        return new SongYearRecheckStatusDto
        {
            Job = statusService.GetStatus(),
            PendingSongs = pending,
            ReliableSongs = reliable,
            TotalSongs = total
        };
    }
}
