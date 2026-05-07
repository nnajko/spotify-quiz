using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizPlays.Commands;

/// <summary>
/// Marks a play session as completed. Idempotent — calling twice keeps the original
/// CompletedAt. Anonymous-allowed because the matching Start was anonymous-allowed.
/// </summary>
public sealed record CompleteQuizPlayCommand : ICommand
{
    public required Guid SessionId { get; init; }
}

internal sealed class CompleteQuizPlayCommandHandler(
    IApplicationDbContext context
) : ICommandHandler<CompleteQuizPlayCommand>
{
    public async Task<Result> Handle(CompleteQuizPlayCommand command, CancellationToken cancellationToken = default)
    {
        var session = await context.QuizPlaySessions
            .FirstOrDefaultAsync(s => s.Id == command.SessionId, cancellationToken)
            .ConfigureAwait(false);

        if (session is null)
        {
            return Result.Failure(QuizErrors.NotFound);
        }

        if (session.CompletedAt is null)
        {
            session.CompletedAt = DateTimeOffset.UtcNow;
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }
}
