using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.QuizFavorites.Queries;

/// <summary>Returns the public favorite count plus, when authenticated, whether the current user has favorited the quiz.</summary>
public sealed record GetQuizFavoriteQuery : IQuery<QuizFavoriteDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class GetQuizFavoriteQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetQuizFavoriteQuery, QuizFavoriteDto>
{
    public async Task<Result<QuizFavoriteDto>> Handle(GetQuizFavoriteQuery query, CancellationToken cancellationToken = default)
    {
        var count = await context.QuizFavorites
            .CountAsync(f => f.QuizId == query.QuizId, cancellationToken)
            .ConfigureAwait(false);

        var favorited = false;
        if (currentUser.UserId is { } uid)
        {
            favorited = await context.QuizFavorites
                .AnyAsync(f => f.QuizId == query.QuizId && f.UserId == uid, cancellationToken)
                .ConfigureAwait(false);
        }

        return new QuizFavoriteDto { Count = count, Favorited = favorited };
    }
}
