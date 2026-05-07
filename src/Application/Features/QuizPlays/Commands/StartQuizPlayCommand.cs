using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizPlays.Commands;

/// <summary>
/// Records the start of a play session. Anonymous-allowed; the resulting SessionId is the
/// handle the player passes back to <see cref="CompleteQuizPlayCommand"/> when they finish.
/// </summary>
public sealed record StartQuizPlayCommand : ICommand<QuizPlaySessionDto>
{
    public required Guid QuizId { get; init; }
    public required QuizPlayMode Mode { get; init; }
}

internal sealed class StartQuizPlayCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : ICommandHandler<StartQuizPlayCommand, QuizPlaySessionDto>
{
    public async Task<Result<QuizPlaySessionDto>> Handle(StartQuizPlayCommand command, CancellationToken cancellationToken = default)
    {
        // Only public quizzes can be played — drafts/pending wouldn't be reachable from the
        // public play page anyway, but defensive check protects from spammed analytics rows.
        var quiz = await context.Quizzes
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null)
        {
            return Result.Failure<QuizPlaySessionDto>(QuizErrors.NotFound);
        }

        if (quiz.PublicationStatus != PublicationStatus.Approved)
        {
            return Result.Failure<QuizPlaySessionDto>(QuizErrors.NotFound);
        }

        var session = new QuizPlaySession
        {
            QuizId = command.QuizId,
            UserId = currentUser.UserId,
            Mode = command.Mode,
            StartedAt = DateTimeOffset.UtcNow
        };

        context.QuizPlaySessions.Add(session);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new QuizPlaySessionDto { SessionId = session.Id };
    }
}
