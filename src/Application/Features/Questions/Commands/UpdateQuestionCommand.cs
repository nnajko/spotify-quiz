using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.Quizzes;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Questions.Commands;

public sealed record UpdateQuestionCommand : ICommand<QuestionDto>
{
    public required Guid Id { get; init; }
    public required string Question { get; init; }
    public required string Answer { get; init; }
}

internal sealed class UpdateQuestionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<UpdateQuestionCommand, QuestionDto>
{
    public async Task<Result<QuestionDto>> Handle(UpdateQuestionCommand command, CancellationToken cancellationToken = default)
    {
        var question = await context.Questions
            .Include(x => x.Sections)
            .ThenInclude(x => x.Quizzes)
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (question == null)
        {
            return Result.Failure<QuestionDto>(QuestionErrors.NotFound);
        }

        // Check authorization: user must own at least one quiz that contains a section with this question, or be admin
        if (!currentUser.IsAdmin)
        {
            var userOwnsQuiz = question.Sections
                .SelectMany(s => s.Quizzes)
                .Any(q => q.OwnerId == currentUser.UserId);
            if (!userOwnsQuiz)
            {
                return Result.Failure<QuestionDto>(QuestionErrors.NotAuthorized);
            }
        }

        var affectedQuizzes = question.Sections.SelectMany(s => s.Quizzes).Distinct().ToList();
        QuizModeration.RequireReapprovalAfterOwnerEdit(affectedQuizzes, currentUser);

        var entry = context.Questions.Entry(question);
        entry.CurrentValues.SetValues(new
        {
            SongQuestion = command.Question,
            SongAnswer = command.Answer
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache(affectedQuizzes, cacheInvalidation);

        return new QuestionDto
        {
            Id = question.Id,
            SongId = question.SongId,
            Question = command.Question,
            Answer = command.Answer
        };
    }
}