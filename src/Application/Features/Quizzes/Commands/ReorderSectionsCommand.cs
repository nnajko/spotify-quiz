using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

public sealed record ReorderSectionsCommand : ICommand
{
    public required Guid QuizId { get; init; }
    public required IReadOnlyList<Guid> OrderedSectionIds { get; init; }
}

internal sealed class ReorderSectionsCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<ReorderSectionsCommand>
{
    public async Task<Result> Handle(ReorderSectionsCommand command, CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .Include(x => x.Sections)
            .FirstOrDefaultAsync(x => x.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure(QuizErrors.NotFound);
        }

        if (!currentUser.IsAdmin && quiz.OwnerId != currentUser.UserId)
        {
            return Result.Failure(QuizErrors.NotAuthorized);
        }

        // The provided list must exactly match the quiz's section IDs (no missing, no extras).
        var quizSectionIds = quiz.Sections.Select(s => s.Id).ToHashSet();
        if (quizSectionIds.Count != command.OrderedSectionIds.Count
            || !quizSectionIds.SetEquals(command.OrderedSectionIds))
        {
            return Result.Failure(QuizErrors.InvalidSectionOrder);
        }

        QuizModeration.RequireReapprovalAfterOwnerEdit([quiz], currentUser);
        for (var i = 0; i < command.OrderedSectionIds.Count; i++)
        {
            var section = quiz.Sections.First(s => s.Id == command.OrderedSectionIds[i]);
            section.Order = i;
        }

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        cacheInvalidation.InvalidateQuiz(quiz.Id);
        return Result.Success();
    }
}
