using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Quizzes;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Sections.Commands;

public sealed record DeleteSectionCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteSectionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<DeleteSectionCommand>
{
    public async Task<Result> Handle(DeleteSectionCommand command, CancellationToken cancellationToken = default)
    {
        var section = await context.Sections
            .Include(x => x.Questions)
            .Include(x => x.Quizzes)
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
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

        // Capture affected quizzes before the section (and its quiz links) is removed
        var affectedQuizzes = section.Quizzes.ToList();
        QuizModeration.RequireReapprovalAfterOwnerEdit(affectedQuizzes, currentUser);

        // Remove all questions from the section first
        section.Questions.Clear();

        context.Sections.Remove(section);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache(affectedQuizzes, cacheInvalidation);

        return Result.Success();
    }
}