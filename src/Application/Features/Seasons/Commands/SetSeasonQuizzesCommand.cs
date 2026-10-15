using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Seasons.Queries;

using Domain.Common;
using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Seasons.Commands;

/// <summary>
/// Replaces a season's curated list with the given quizzes, in order. Newly added quizzes must
/// be published; quizzes already on the list may stay while they wait for review. Admin only.
/// </summary>
public sealed record SetSeasonQuizzesCommand : ICommand<IReadOnlyList<AdminSeasonQuizDto>>
{
    public required string Slug { get; init; }
    public required IReadOnlyList<Guid> QuizIds { get; init; }
}

internal sealed class SetSeasonQuizzesCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<SetSeasonQuizzesCommand, IReadOnlyList<AdminSeasonQuizDto>>
{
    public async Task<Result<IReadOnlyList<AdminSeasonQuizDto>>> Handle(
        SetSeasonQuizzesCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<IReadOnlyList<AdminSeasonQuizDto>>(UserErrors.NotAuthorized);
        }

        var season = SeasonCatalog.Find(command.Slug);
        if (season is null)
        {
            return Result.Failure<IReadOnlyList<AdminSeasonQuizDto>>(SeasonErrors.NotFound);
        }

        var ids = command.QuizIds ?? [];
        if (ids.Count > SeasonErrors.MaxQuizzes)
        {
            return Result.Failure<IReadOnlyList<AdminSeasonQuizDto>>(SeasonErrors.TooManyQuizzes);
        }

        if (ids.Distinct().Count() != ids.Count)
        {
            return Result.Failure<IReadOnlyList<AdminSeasonQuizDto>>(SeasonErrors.DuplicateQuiz);
        }

        var existing = await context.SeasonQuizzes
            .Where(s => s.SeasonSlug == season.Slug)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var existingIds = existing.Select(s => s.QuizId).ToHashSet();

        var statuses = await context.Quizzes
            .AsNoTracking()
            .Where(q => ids.Contains(q.Id))
            .Select(q => new { q.Id, q.PublicationStatus })
            .ToDictionaryAsync(q => q.Id, q => q.PublicationStatus, cancellationToken)
            .ConfigureAwait(false);

        if (statuses.Count != ids.Count)
        {
            return Result.Failure<IReadOnlyList<AdminSeasonQuizDto>>(SeasonErrors.QuizNotFound);
        }

        if (ids.Any(id => !existingIds.Contains(id) && statuses[id] != PublicationStatus.Approved))
        {
            return Result.Failure<IReadOnlyList<AdminSeasonQuizDto>>(SeasonErrors.QuizNotPublished);
        }

        var now = timeProvider.GetUtcNow();
        var byQuiz = existing.ToDictionary(s => s.QuizId);

        context.SeasonQuizzes.RemoveRange(existing.Where(s => !ids.Contains(s.QuizId)));
        for (var i = 0; i < ids.Count; i++)
        {
            if (byQuiz.TryGetValue(ids[i], out var row))
            {
                row.SortOrder = i;
            }
            else
            {
                context.SeasonQuizzes.Add(new SeasonQuiz
                {
                    SeasonSlug = season.Slug,
                    QuizId = ids[i],
                    SortOrder = i,
                    AddedOnUtc = now
                });
            }
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        cacheInvalidation.InvalidateSeason(season.Slug);

        return Result.Success(await SeasonQuizList.LoadAsync(context, season.Slug, cancellationToken).ConfigureAwait(false));
    }
}
