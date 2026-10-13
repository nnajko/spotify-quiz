using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;
using Domain.Events;

namespace Application.Features.Quizzes;

/// <summary>
/// Keeps moderation and caching in sync when quiz content changes.
/// </summary>
internal static class QuizModeration
{
    /// <summary>
    /// Sends approved quizzes back to the approval queue when their owner (not an admin) edits them,
    /// so content can't be swapped out after moderation. Call on tracked quizzes before SaveChanges.
    /// </summary>
    public static void RequireReapprovalAfterOwnerEdit(IEnumerable<Quiz> quizzes, ICurrentUser currentUser)
    {
        if (currentUser.IsAdmin)
        {
            return;
        }

        foreach (Quiz quiz in quizzes)
        {
            if (quiz.PublicationStatus == PublicationStatus.Approved)
            {
                quiz.PublicationStatus = PublicationStatus.PendingApproval;
                quiz.RejectionReason = null;
                quiz.ModerationFeedback = null;
                quiz.ReviewedAt = null;
                quiz.ReviewedById = null;

                // Dispatched after SaveChanges; queues the automated moderation review.
                quiz.AddDomainEvent(new QuizSubmittedForReviewDomainEvent(quiz.Id));
            }
        }
    }

    /// <summary>
    /// Invalidates the cached quiz and public listings for each affected quiz. Call after SaveChanges.
    /// </summary>
    public static void InvalidateCache(IEnumerable<Quiz> quizzes, ICacheInvalidationService cacheInvalidation)
    {
        foreach (Quiz quiz in quizzes)
        {
            cacheInvalidation.InvalidateQuiz(quiz.Id);
        }
    }
}
