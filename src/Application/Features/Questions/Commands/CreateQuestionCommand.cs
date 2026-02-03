using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Questions.Commands;

public sealed record CreateQuestionCommand : ICommand<Question>
{
    public required Guid SongId { get; init; }
    public required string Question { get; init; }
    public required string Answer { get; init; }
}

internal sealed class CreateQuestionCommandHandler
(
    IApplicationDbContext context
) : ICommandHandler<CreateQuestionCommand, Question>
{
    public async Task<Result<Question>> Handle(CreateQuestionCommand command,
        CancellationToken cancellationToken = default)
    {
        var songExists = await context.Songs.AnyAsync(x => x.Id == command.SongId, cancellationToken).ConfigureAwait(false);
        if (!songExists)
        {
            return Result.Failure<Question>(SongErrors.NotFound);
        }

        var question = new Question
        {
            SongQuestion = command.Question,
            SongAnswer = command.Answer,
            SongId = command.SongId
        };

        context.Questions.Add(question);
        
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return question;
    }
}