using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Quizzes;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Questions.Commands;

public sealed record DeleteQuestionCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteQuestionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<DeleteQuestionCommand>
{
    public async Task<Result> Handle(DeleteQuestionCommand command, CancellationToken cancellationToken = default)
    {
        var question = await context.Questions
            .Include(x => x.Sections)
            .ThenInclude(x => x.Quizzes)
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (question == null)
        {
            return Result.Failure(QuestionErrors.NotFound);
        }

        // Check authorization: user must own at least one quiz that contains a section with this question, or be admin
        if (!currentUser.IsAdmin)
        {
            var userOwnsQuiz = question.Sections
                .SelectMany(s => s.Quizzes)
                .Any(q => q.OwnerId == currentUser.UserId);
            if (!userOwnsQuiz)
            {
                return Result.Failure(QuestionErrors.NotAuthorized);
            }
        }

        // Capture affected quizzes before the question (and its section links) is removed
        var affectedQuizzes = question.Sections.SelectMany(s => s.Quizzes).Distinct().ToList();
        QuizModeration.RequireReapprovalAfterOwnerEdit(affectedQuizzes, currentUser);

        context.Questions.Remove(question);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache(affectedQuizzes, cacheInvalidation);

        return Result.Success();
    }
}