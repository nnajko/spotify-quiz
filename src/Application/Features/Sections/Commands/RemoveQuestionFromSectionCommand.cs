using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Quizzes;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Sections.Commands;

public sealed record RemoveQuestionFromSectionCommand : ICommand
{
    public required Guid SectionId { get; init; }
    public required Guid QuestionId { get; init; }
}

internal sealed class RemoveQuestionFromSectionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<RemoveQuestionFromSectionCommand>
{
    public async Task<Result> Handle(RemoveQuestionFromSectionCommand command, CancellationToken cancellationToken = default)
    {
        var section = await context.Sections
            .Include(x => x.Questions)
            .Include(x => x.Quizzes)
            .FirstOrDefaultAsync(x => x.Id == command.SectionId, cancellationToken)
            .ConfigureAwait(false);

        if (section == null)
        {
            return Result.Failure(SectionErrors.NotFound);
        }

        // Check authorization: user must own at least one quiz containing this section, or be admin
        if (!currentUser.IsAdmin)
        {
            var userOwnsQuiz = section.Quizzes.Any(q => q.OwnerId == currentUser.UserId);
            if (!userOwnsQuiz)
            {
                return Result.Failure(SectionErrors.NotAuthorized);
            }
        }

        var question = section.Questions.FirstOrDefault(q => q.Id == command.QuestionId);
        if (question == null)
        {
            return Result.Failure(QuestionErrors.NotFound);
        }

        section.Questions.Remove(question);

        QuizModeration.RequireReapprovalAfterOwnerEdit(section.Quizzes, currentUser);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache(section.Quizzes, cacheInvalidation);

        return Result.Success();
    }
}