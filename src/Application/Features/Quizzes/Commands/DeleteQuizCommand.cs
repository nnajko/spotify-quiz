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
    IApplicationDbContext context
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

        // Clear sections association (but don't delete sections themselves)
        quiz.Sections.Clear();
        
        context.Quizzes.Remove(quiz);

        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
