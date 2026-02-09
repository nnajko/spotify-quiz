using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

/// <summary>
/// Response DTO for quiz approval.
/// </summary>
public sealed record QuizApprovalDto
{
    public required Guid Id { get; init; }
    public required string PublicationStatus { get; init; }
    public required DateTimeOffset ReviewedAt { get; init; }
    public required Guid ReviewedById { get; init; }
}

/// <summary>
/// Command to approve a pending quiz. Admin only.
/// </summary>
public sealed record ApproveQuizCommand : ICommand<QuizApprovalDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class ApproveQuizCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<ApproveQuizCommand, QuizApprovalDto>
{
    public async Task<Result<QuizApprovalDto>> Handle(
        ApproveQuizCommand command,
        CancellationToken cancellationToken = default)
    {
        // This is admin-only (enforced at endpoint level)
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<QuizApprovalDto>(QuizErrors.NotAuthorized);
        }

        var quiz = await context.Quizzes
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizApprovalDto>(QuizErrors.NotFound);
        }

        // Check current status - should be PendingApproval
        if (quiz.PublicationStatus != PublicationStatus.PendingApproval)
        {
            return Result.Failure<QuizApprovalDto>(QuizErrors.NotPending);
        }

        // Approve the quiz
        quiz.PublicationStatus = PublicationStatus.Approved;
        quiz.RejectionReason = null;
        quiz.ReviewedAt = DateTimeOffset.UtcNow;
        quiz.ReviewedById = currentUser.UserId;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Invalidate cache (quiz is now public)
        cacheInvalidation.InvalidateQuiz(quiz.Id);

        return new QuizApprovalDto
        {
            Id = quiz.Id,
            PublicationStatus = quiz.PublicationStatus.ToString(),
            ReviewedAt = quiz.ReviewedAt!.Value,
            ReviewedById = quiz.ReviewedById!.Value
        };
    }
}
