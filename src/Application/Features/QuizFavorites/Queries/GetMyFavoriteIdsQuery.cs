using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizFavorites.Queries;

/// <summary>
/// Lightweight: returns just the quiz IDs the current user has favorited. Lets the
/// /explore page render filled-vs-empty bookmark icons without making N round-trips.
/// </summary>
public sealed record GetMyFavoriteIdsQuery : IQuery<IReadOnlyList<Guid>>;

internal sealed class GetMyFavoriteIdsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetMyFavoriteIdsQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(GetMyFavoriteIdsQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure<IReadOnlyList<Guid>>(UserErrors.NotAuthorized);
        }

        var ids = await context.QuizFavorites
            .Where(f => f.UserId == currentUser.UserId.Value)
            .Select(f => f.QuizId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return ids;
    }
}
