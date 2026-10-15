using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

/// <summary>
/// Response DTO for unpublishing a quiz.
/// </summary>
public sealed record QuizUnpublishDto
{
    public required Guid Id { get; init; }
    public required string PublicationStatus { get; init; }
    public required DateTimeOffset ReviewedAt { get; init; }
    public required Guid ReviewedById { get; init; }
}

/// <summary>
/// Command to unpublish an approved quiz. Admin only.
/// This revokes the approval and returns the quiz to Draft status.
/// </summary>
public sealed record UnpublishQuizCommand : ICommand<QuizUnpublishDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class UnpublishQuizCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<UnpublishQuizCommand, QuizUnpublishDto>
{
    public async Task<Result<QuizUnpublishDto>> Handle(
        UnpublishQuizCommand command,
        CancellationToken cancellationToken = default)
    {
        // This is admin-only (enforced at endpoint level)
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<QuizUnpublishDto>(QuizErrors.NotAuthorized);
        }

        var quiz = await context.Quizzes
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizUnpublishDto>(QuizErrors.NotFound);
        }

        // Check current status - should be Approved
        if (quiz.PublicationStatus != PublicationStatus.Approved)
        {
            return Result.Failure<QuizUnpublishDto>(QuizErrors.NotAuthorized);
        }

        // Unpublish (back to Draft)
        quiz.PublicationStatus = PublicationStatus.Draft;
        quiz.RejectionReason = null;
        quiz.ReviewedAt = DateTimeOffset.UtcNow;
        quiz.ReviewedById = currentUser.UserId;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Invalidate cache (quiz is no longer public)
        // It was approved until now, so its public pages must go.
        cacheInvalidation.InvalidateQuiz(quiz, wasPublic: true);

        return new QuizUnpublishDto
        {
            Id = quiz.Id,
            PublicationStatus = quiz.PublicationStatus.ToString(),
            ReviewedAt = quiz.ReviewedAt!.Value,
            ReviewedById = quiz.ReviewedById!.Value
        };
    }
}