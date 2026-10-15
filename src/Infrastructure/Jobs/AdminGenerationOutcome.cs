using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Common;
using Domain.Entities;
using Domain.Enums;
using Domain.Events;

using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Jobs;

/// <summary>
/// What happens to a freshly generated quiz when an admin generated it from the backoffice:
/// publish it straight away, or send it through review (with the AI moderation) when it's meant
/// for a season page, and append it to that season's curated list. The caller saves.
/// </summary>
internal static class AdminGenerationOutcome
{
    public static async Task ApplyAsync(
        IApplicationDbContext dbContext,
        Quiz quiz,
        QuizGenerationExtras? extras,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (extras is null)
        {
            return;
        }

        var season = SeasonCatalog.Find(extras.AddToSeason);

        if (extras.PublishImmediately)
        {
            // The admin is the reviewer, as when they approve a quiz by hand.
            quiz.PublicationStatus = PublicationStatus.Approved;
            quiz.ReviewedAt = now;
            quiz.ReviewedById = extras.ReviewerId;
        }
        else if (season is not null)
        {
            // Season pages only show approved quizzes, so queue it for review like a user
            // submission; the moderation review runs as usual.
            quiz.PublicationStatus = PublicationStatus.PendingApproval;
            quiz.AddDomainEvent(new QuizSubmittedForReviewDomainEvent(quiz.Id));
        }

        if (season is null)
        {
            return;
        }

        var lastOrder = await dbContext.SeasonQuizzes
            .Where(s => s.SeasonSlug == season.Slug)
            .Select(s => (int?)s.SortOrder)
            .MaxAsync(cancellationToken)
            .ConfigureAwait(false);

        dbContext.SeasonQuizzes.Add(new SeasonQuiz
        {
            SeasonSlug = season.Slug,
            QuizId = quiz.Id,
            SortOrder = (lastOrder ?? -1) + 1,
            AddedOnUtc = now
        });
    }
}
