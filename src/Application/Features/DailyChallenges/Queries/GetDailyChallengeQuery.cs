using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using SharedKernel;

namespace Application.Features.DailyChallenges.Queries;

/// <summary>
/// Today's daily challenge (created on first access), with the caller's progress. Anonymous
/// callers pass the player key stored in their browser; logged-in callers are identified by
/// their account.
/// </summary>
public sealed record GetDailyChallengeQuery(string? PlayerKey) : IQuery<DailyChallengeDto>;

internal sealed class GetDailyChallengeQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    TimeProvider timeProvider
) : IQueryHandler<GetDailyChallengeQuery, DailyChallengeDto>
{
    public async Task<Result<DailyChallengeDto>> Handle(GetDailyChallengeQuery query, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var today = DailyChallengeCalendar.StockholmDate(now);

        var challengeResult = await DailyChallengeStore.GetOrCreateAsync(context, today, cancellationToken).ConfigureAwait(false);
        if (challengeResult.IsFailure)
        {
            return Result.Failure<DailyChallengeDto>(challengeResult.ApplicationError);
        }

        var challenge = challengeResult.Value;
        var playerKey = DailyPlayer.IsValidKey(query.PlayerKey) ? query.PlayerKey : null;

        var result = currentUser.UserId is not null || playerKey is not null
            ? await DailyPlayer.FindResultAsync(context, challenge.Id, currentUser.UserId, playerKey, cancellationToken).ConfigureAwait(false)
            : null;

        return DailyChallengeMapping.ToDto(challenge, result, now);
    }
}
