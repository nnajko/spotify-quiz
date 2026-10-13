using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Quizzes;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Sections.Commands;

public sealed record AddQuestionToSectionCommand : ICommand
{
    public required Guid QuestionId { get; init; }
    public required Guid SectionId { get; init; }
}

internal sealed class AddQuestionToSectionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<AddQuestionToSectionCommand>
{
    public async Task<Result> Handle(AddQuestionToSectionCommand command, CancellationToken cancellationToken = default)
    {
        var question = await context.Questions.FirstOrDefaultAsync(x => x.Id == command.QuestionId, cancellationToken)
            .ConfigureAwait(false);

        if (question == null)
        {
            return Result.Failure(QuestionErrors.NotFound);
        }

        var section = await context.Sections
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

        section.Questions.Add(question);
        QuizModeration.RequireReapprovalAfterOwnerEdit(section.Quizzes, currentUser);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache(section.Quizzes, cacheInvalidation);

        return Result.Success();
    }
}