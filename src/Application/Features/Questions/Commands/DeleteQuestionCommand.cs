using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Questions.Commands;

public sealed record DeleteQuestionCommand : ICommand
{
    public required Guid Id { get; init; }
}

internal sealed class DeleteQuestionCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<DeleteQuestionCommand>
{
    public async Task<Result> Handle(DeleteQuestionCommand command, CancellationToken cancellationToken = default)
    {
        var question = await context.Questions
            .FirstOrDefaultAsync(x => x.Id == command.Id, cancellationToken)
            .ConfigureAwait(false);

        if (question == null)
        {
            return Result.Failure(QuestionErrors.NotFound);
        }

        context.Questions.Remove(question);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
