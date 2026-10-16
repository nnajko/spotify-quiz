using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;
using Domain.Events;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

/// <summary>
/// Response DTO for quiz submission.
/// </summary>
public sealed record QuizSubmissionDto
{
    public required Guid Id { get; init; }
    public required string PublicationStatus { get; init; }
}

/// <summary>
/// Command to submit a quiz for admin approval.
/// Only the quiz owner can submit their quiz.
/// </summary>
public sealed record SubmitQuizForApprovalCommand : ICommand<QuizSubmissionDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class SubmitQuizForApprovalCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<SubmitQuizForApprovalCommand, QuizSubmissionDto>
{
    public async Task<Result<QuizSubmissionDto>> Handle(
        SubmitQuizForApprovalCommand command,
        CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizSubmissionDto>(QuizErrors.NotFound);
        }

        // Check authorization: user must be the owner
        if (quiz.OwnerId != currentUser.UserId)
        {
            return Result.Failure<QuizSubmissionDto>(QuizErrors.NotAuthorized);
        }

        // Parties started straight from a playlist have no questions to review or publish.
        if (quiz.IsPartyOnly)
        {
            return Result.Failure<QuizSubmissionDto>(PartyErrors.CannotPublish);
        }

        // Check current status - can only submit if Draft
        if (quiz.PublicationStatus == PublicationStatus.PendingApproval)
        {
            return Result.Failure<QuizSubmissionDto>(QuizErrors.AlreadyPending);
        }

        if (quiz.PublicationStatus == PublicationStatus.Approved)
        {
            return Result.Failure<QuizSubmissionDto>(QuizErrors.AlreadyApproved);
        }

        if (quiz.PublicationStatus == PublicationStatus.Rejected)
        {
            return Result.Failure<QuizSubmissionDto>(QuizErrors.AlreadyRejected);
        }

        // Submit for approval
        quiz.PublicationStatus = PublicationStatus.PendingApproval;
        quiz.RejectionReason = null;
        quiz.ModerationFeedback = null;
        quiz.ReviewedAt = null;
        quiz.ReviewedById = null;

        // Dispatched after SaveChanges; queues the automated moderation review.
        quiz.AddDomainEvent(new QuizSubmittedForReviewDomainEvent(quiz.Id));

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Invalidate cache (quiz status changed)
        cacheInvalidation.InvalidateQuiz(quiz);

        return new QuizSubmissionDto
        {
            Id = quiz.Id,
            PublicationStatus = quiz.PublicationStatus.ToString()
        };
    }
}