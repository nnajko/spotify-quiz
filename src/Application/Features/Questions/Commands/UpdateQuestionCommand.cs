using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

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
    IApplicationDbContext context
) : ICommandHandler<UpdateQuestionCommand, QuestionDto>
{
    public async Task<Result<QuestionDto>> Handle(UpdateQuestionCommand command, CancellationToken cancellationToken = default)
    {
        var question = await context.Questions
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (question == null)
        {
            return Result.Failure<QuestionDto>(QuestionErrors.NotFound);
        }

        var entry = context.Questions.Entry(question);
        entry.CurrentValues.SetValues(new 
        { 
            SongQuestion = command.Question, 
            SongAnswer = command.Answer
        });

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new QuestionDto
        {
            Id = question.Id,
            SongId = question.SongId,
            Question = command.Question,
            Answer = command.Answer
        };
    }
}
