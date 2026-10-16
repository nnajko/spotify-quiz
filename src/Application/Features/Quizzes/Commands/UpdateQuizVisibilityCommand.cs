using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

/// <summary>
/// Response DTO for visibility update.
/// </summary>
public sealed record QuizVisibilityDto
{
    public required Guid Id { get; init; }
    public required bool IsPublic { get; init; }
    public required string PublicationStatus { get; init; }
}

/// <summary>
/// Command to update a quiz's public visibility. Admin-only.
/// Sets the PublicationStatus to Approved or Draft directly.
/// </summary>
public sealed record UpdateQuizVisibilityCommand : ICommand<QuizVisibilityDto>
{
    public required Guid QuizId { get; init; }
    public required bool IsPublic { get; init; }
}

internal sealed class UpdateQuizVisibilityCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<UpdateQuizVisibilityCommand, QuizVisibilityDto>
{
    public async Task<Result<QuizVisibilityDto>> Handle(
        UpdateQuizVisibilityCommand command,
        CancellationToken cancellationToken = default)
    {
        // This command is now admin-only for directly setting visibility
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<QuizVisibilityDto>(QuizErrors.NotAuthorized);
        }

        var quiz = await context.Quizzes
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizVisibilityDto>(QuizErrors.NotFound);
        }

        if (command.IsPublic && quiz.IsPartyOnly)
        {
            return Result.Failure<QuizVisibilityDto>(PartyErrors.CannotPublish);
        }

        var wasPublic = quiz.IsPublic;

        // Admin can directly set the status to Approved or Draft
        quiz.PublicationStatus = command.IsPublic
            ? PublicationStatus.Approved
            : PublicationStatus.Draft;

        // Clear rejection info if making public
        if (command.IsPublic)
        {
            quiz.RejectionReason = null;
        }

        quiz.ReviewedAt = DateTimeOffset.UtcNow;
        quiz.ReviewedById = currentUser.UserId;

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        cacheInvalidation.InvalidateQuiz(quiz, wasPublic);

        return new QuizVisibilityDto
        {
            Id = quiz.Id,
            IsPublic = quiz.IsPublic,
            PublicationStatus = quiz.PublicationStatus.ToString()
        };
    }
}