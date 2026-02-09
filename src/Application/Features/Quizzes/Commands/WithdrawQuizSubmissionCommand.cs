using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

/// <summary>
/// Command to withdraw a pending quiz submission.
/// Only the quiz owner can withdraw their submission.
/// </summary>
public sealed record WithdrawQuizSubmissionCommand : ICommand<QuizSubmissionDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class WithdrawQuizSubmissionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<WithdrawQuizSubmissionCommand, QuizSubmissionDto>
{
    public async Task<Result<QuizSubmissionDto>> Handle(
        WithdrawQuizSubmissionCommand command,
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

        // Check current status - can only withdraw if PendingApproval
        if (quiz.PublicationStatus != PublicationStatus.PendingApproval)
        {
            return Result.Failure<QuizSubmissionDto>(QuizErrors.CannotWithdraw);
        }

        // Withdraw submission (back to Draft)
        quiz.PublicationStatus = PublicationStatus.Draft;
        quiz.RejectionReason = null;
        quiz.ReviewedAt = null;
        quiz.ReviewedById = null;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Invalidate cache (quiz status changed)
        cacheInvalidation.InvalidateQuiz(quiz.Id);

        return new QuizSubmissionDto
        {
            Id = quiz.Id,
            PublicationStatus = quiz.PublicationStatus.ToString()
        };
    }
}
