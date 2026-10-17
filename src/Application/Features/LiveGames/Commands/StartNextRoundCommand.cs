using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.Quizzes.Queries;

using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.LiveGames.Commands;

/// <summary>
/// "Kör igen": plays another quiz (or the same one) on a finished live game, keeping the join
/// code, players, teams and a paired TV. Only the signed-in host who created the game may do it,
/// with the game's host key, and only with a quiz they're allowed to see.
/// </summary>
public sealed record StartNextRoundCommand : ICommand
{
    public required string Code { get; init; }
    public required string HostKey { get; init; }
    public required Guid QuizId { get; init; }
}

internal sealed partial class StartNextRoundCommandHandler(
    IQueryHandler<GetQuizQuery, QuizDto> getQuiz,
    ILiveGameStore store,
    ICurrentUser currentUser,
    IPreviewRefresher previewRefresher,
    TimeProvider timeProvider,
    ILogger<StartNextRoundCommandHandler> logger
) : ICommandHandler<StartNextRoundCommand>
{
    public async Task<Result> Handle(StartNextRoundCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure(LiveGameErrors.NotAuthorized);
        }

        var game = store.Find(command.Code);
        if (game is null)
        {
            return Result.Failure(LiveGameErrors.NotFound);
        }

        if (game.HostUserId != userId || !game.IsHostKey(command.HostKey))
        {
            return Result.Failure(LiveGameErrors.NotAuthorized);
        }

        if (game.Phase != LiveGamePhase.Finished)
        {
            return Result.Failure(LiveGameErrors.InvalidPhase);
        }

        var round = await LiveGameRoundLoader
            .LoadAsync(getQuiz, previewRefresher, timeProvider.GetUtcNow(), command.QuizId, cancellationToken)
            .ConfigureAwait(false);
        if (round.IsFailure)
        {
            return Result.Failure(round.ApplicationError);
        }

        var result = game.StartNextRound(round.Value, timeProvider.GetUtcNow());
        if (result.IsSuccess)
        {
            LogNextRound(game.Code, round.Value.QuizId, game.RoundNumber);
        }

        return result;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Live game {Code} started round {Round} with quiz {QuizId}")]
    private partial void LogNextRound(string code, Guid quizId, int round);
}
