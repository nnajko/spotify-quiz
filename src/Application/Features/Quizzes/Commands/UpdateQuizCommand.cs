using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Commands;

public sealed record UpdateQuizCommand : ICommand<QuizDto>
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string DecisiveQuestion { get; init; }
    public required string DecisiveAnswer { get; init; }
}

internal sealed class UpdateQuizCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<UpdateQuizCommand, QuizDto>
{
    public async Task<Result<QuizDto>> Handle(UpdateQuizCommand command, CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .Include(x => x.Sections)
            .ThenInclude(x => x.Questions)
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (quiz == null)
        {
            return Result.Failure<QuizDto>(QuizErrors.NotFound);
        }

        var entry = context.Quizzes.Entry(quiz);
        entry.CurrentValues.SetValues(new 
        { 
            Title = command.Title, 
            Description = command.Description,
            DecisiveQuestion = command.DecisiveQuestion,
            DecisiveAnswer = command.DecisiveAnswer
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new QuizDto
        {
            Id = quiz.Id,
            Title = command.Title,
            Description = command.Description,
            DecisiveQuestion = command.DecisiveQuestion,
            DecisiveAnswer = command.DecisiveAnswer,
            Sections = quiz.Sections.Select(s => new SectionDto
            {
                Id = s.Id,
                Title = s.Title,
                Description = s.Description,
                Questions = s.Questions.Select(q => new QuestionDto
                {
                    Id = q.Id,
                    SongId = q.SongId,
                    Question = q.SongQuestion,
                    Answer = q.SongAnswer
                }).ToList()
            }).ToList()
        };
    }
}
