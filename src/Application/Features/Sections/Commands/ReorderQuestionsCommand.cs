using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Quizzes;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Sections.Commands;

public sealed record ReorderQuestionsCommand : ICommand
{
    public required Guid SectionId { get; init; }
    public required IReadOnlyList<Guid> OrderedQuestionIds { get; init; }
}

internal sealed class ReorderQuestionsCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<ReorderQuestionsCommand>
{
    public async Task<Result> Handle(ReorderQuestionsCommand command, CancellationToken cancellationToken = default)
    {
        var section = await context.Sections
            .Include(x => x.Questions)
            .Include(x => x.Quizzes)
            .FirstOrDefaultAsync(x => x.Id == command.SectionId, cancellationToken)
            .ConfigureAwait(false);

        if (section is null)
        {
            return Result.Failure(SectionErrors.NotFound);
        }

        if (!currentUser.IsAdmin && !section.Quizzes.Any(q => q.OwnerId == currentUser.UserId))
        {
            return Result.Failure(SectionErrors.NotAuthorized);
        }

        var sectionQuestionIds = section.Questions.Select(q => q.Id).ToHashSet();
        if (sectionQuestionIds.Count != command.OrderedQuestionIds.Count
            || !sectionQuestionIds.SetEquals(command.OrderedQuestionIds))
        {
            return Result.Failure(SectionErrors.InvalidQuestionOrder);
        }

        for (var i = 0; i < command.OrderedQuestionIds.Count; i++)
        {
            var question = section.Questions.First(q => q.Id == command.OrderedQuestionIds[i]);
            question.Order = i;
        }

        QuizModeration.RequireReapprovalAfterOwnerEdit(section.Quizzes, currentUser);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache(section.Quizzes, cacheInvalidation);
        return Result.Success();
    }
}
