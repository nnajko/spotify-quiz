using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Party.Queries;

/// <summary>
/// How many library songs a party can pick from, overall and per decade. Decades with too few
/// songs for a varied party are left out. Counts only, cached for an hour.
/// </summary>
public sealed record GetPartyDecadesQuery : IQuery<PartyDecadesDto>;

internal sealed class GetPartyDecadesQueryHandler(IApplicationDbContext context, ICacheService cacheService)
    : IQueryHandler<GetPartyDecadesQuery, PartyDecadesDto>
{
    /// <summary>Fewest songs with a reliable year for a decade to be offered.</summary>
    internal const int MinSongsPerDecade = 30;

    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    public async Task<Result<PartyDecadesDto>> Handle(GetPartyDecadesQuery query, CancellationToken cancellationToken = default)
    {
        var cached = cacheService.GetValue<PartyDecadesDto>(CacheKeys.PartyDecades);
        if (cached is not null)
        {
            return cached;
        }

        var withPreview = context.Songs.AsNoTracking().Where(s => s.PreviewUrl != null && s.PreviewUrl != string.Empty);
        var allCount = await withPreview.CountAsync(cancellationToken).ConfigureAwait(false);
        var perDecade = await withPreview
            .Where(s => s.IsYearReliable && s.Year >= Commands.CreateLibraryPartyCommandHandler.FirstDecade)
            .GroupBy(s => s.Year / 10 * 10)
            .Select(g => new { Decade = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var result = new PartyDecadesDto
        {
            AllCount = allCount,
            Decades = [.. perDecade
                .Where(d => d.Count >= MinSongsPerDecade)
                .OrderBy(d => d.Decade)
                .Select(d => new PartyDecadeDto(d.Decade, d.Count))]
        };

        cacheService.SetValue(CacheKeys.PartyDecades, result, CacheDuration);
        return result;
    }
}
