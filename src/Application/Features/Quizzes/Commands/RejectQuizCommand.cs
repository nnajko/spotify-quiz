using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

/// <summary>
/// Response DTO for quiz rejection.
/// </summary>
public sealed record QuizRejectionDto
{
    public required Guid Id { get; init; }
    public required string PublicationStatus { get; init; }
    public required string RejectionReason { get; init; }
    public required DateTimeOffset ReviewedAt { get; init; }
    public required Guid ReviewedById { get; init; }
}

/// <summary>
/// Command to reject a pending quiz. Admin only.
/// Rejection is final - the quiz cannot be resubmitted.
/// </summary>
public sealed record RejectQuizCommand : ICommand<QuizRejectionDto>
{
    public required Guid QuizId { get; init; }
    public required string Reason { get; init; }
}

internal sealed class RejectQuizCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<RejectQuizCommand, QuizRejectionDto>
{
    public async Task<Result<QuizRejectionDto>> Handle(
        RejectQuizCommand command,
        CancellationToken cancellationToken = default)
    {
        // This is admin-only (enforced at endpoint level)
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<QuizRejectionDto>(QuizErrors.NotAuthorized);
        }

        var quiz = await context.Quizzes
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizRejectionDto>(QuizErrors.NotFound);
        }

        // Check current status - should be PendingApproval
        if (quiz.PublicationStatus != PublicationStatus.PendingApproval)
        {
            return Result.Failure<QuizRejectionDto>(QuizErrors.NotPending);
        }

        // Reject the quiz (final)
        quiz.PublicationStatus = PublicationStatus.Rejected;
        quiz.RejectionReason = command.Reason;
        quiz.ReviewedAt = DateTimeOffset.UtcNow;
        quiz.ReviewedById = currentUser.UserId;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Invalidate cache (in case quiz was previously approved)
        cacheInvalidation.InvalidateQuiz(quiz.Id);

        return new QuizRejectionDto
        {
            Id = quiz.Id,
            PublicationStatus = quiz.PublicationStatus.ToString(),
            RejectionReason = quiz.RejectionReason,
            ReviewedAt = quiz.ReviewedAt!.Value,
            ReviewedById = quiz.ReviewedById!.Value
        };
    }
}
