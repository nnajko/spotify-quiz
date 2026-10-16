using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Stats.Queries;

/// <summary>Totals shown as social proof on the landing page. Counts only, no personal data.</summary>
public sealed record PublicStatsDto(int QuizzesCreated, int Plays);

public sealed record GetPublicStatsQuery : IQuery<PublicStatsDto>;

internal sealed class GetPublicStatsQueryHandler(IApplicationDbContext context, ICacheService cacheService)
    : IQueryHandler<GetPublicStatsQuery, PublicStatsDto>
{
    // Rough numbers are fine here, so they're recounted at most once an hour.
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    public async Task<Result<PublicStatsDto>> Handle(GetPublicStatsQuery query, CancellationToken cancellationToken = default)
    {
        var cached = cacheService.GetValue<PublicStatsDto>(CacheKeys.PublicStats);
        if (cached is not null)
        {
            return cached;
        }

        var quizzesCreated = await context.Quizzes.CountAsync(cancellationToken).ConfigureAwait(false);
        var plays = await context.QuizPlaySessions.CountAsync(cancellationToken).ConfigureAwait(false);

        var stats = new PublicStatsDto(quizzesCreated, plays);
        cacheService.SetValue(CacheKeys.PublicStats, stats, CacheDuration);
        return stats;
    }
}
