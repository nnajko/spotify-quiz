using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

public sealed record DeleteQuizCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteQuizCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<DeleteQuizCommand>
{
    public async Task<Result> Handle(DeleteQuizCommand command, CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .Include(x => x.Sections)
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (quiz == null)
        {
            return Result.Failure(QuizErrors.NotFound);
        }

        // Check authorization: user must be the owner or an admin
        if (!currentUser.IsAdmin)
        {
            if (quiz.OwnerId is null || quiz.OwnerId != currentUser.UserId)
            {
                return Result.Failure(QuizErrors.NotAuthorized);
            }
        }

        // Store quiz info before deletion for cache invalidation
        var wasPublic = quiz.IsPublic;

        // Trivia sections belong to this quiz alone, so they go with it (and their questions with
        // them). Music sections are only detached, as before.
        if (quiz.Kind == Domain.Enums.QuizKind.Trivia)
        {
            context.Sections.RemoveRange(quiz.Sections);
        }

        // Clear sections association (but don't delete sections themselves)
        quiz.Sections.Clear();

        context.Quizzes.Remove(quiz);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // Invalidate cache if quiz was public
        if (wasPublic)
        {
            cacheInvalidation.InvalidateQuiz(quiz, wasPublic: true);
        }

        return Result.Success();
    }
}