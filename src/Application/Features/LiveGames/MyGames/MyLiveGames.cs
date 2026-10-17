using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.TvDisplay;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.LiveGames.MyGames;

/// <summary>An unfinished live game the signed-in host can continue or end from any device.</summary>
public sealed record MyLiveGameDto
{
    public required string Code { get; init; }
    public required Guid QuizId { get; init; }
    public required string QuizTitle { get; init; }
    public required LiveGamePhase Phase { get; init; }
    public required int PlayerCount { get; init; }
    public required DateTimeOffset LastActivityAt { get; init; }
    public required bool TvPaired { get; init; }
}

/// <summary>What the host page needs to take over a game on another device.</summary>
public sealed record LiveGameHostAccessDto
{
    public required string Code { get; init; }
    public required Guid QuizId { get; init; }
    public required string HostKey { get; init; }
}

/// <summary>The current user's unfinished live games, most recently used first. Never includes host keys.</summary>
public sealed record GetMyLiveGamesQuery : IQuery<IReadOnlyList<MyLiveGameDto>>;

/// <summary>
/// Returns the host key of one of the current user's games so a signed-in host can resume it on
/// another device. Owner only; other users' games look like they don't exist.
/// </summary>
public sealed record GetLiveGameHostAccessQuery : IQuery<LiveGameHostAccessDto>
{
    public required string Code { get; init; }
}

/// <summary>Ends one of the current user's games (players see the final results).</summary>
public sealed record EndMyLiveGameCommand : ICommand
{
    public required string Code { get; init; }
}

internal static class MyLiveGames
{
    /// <summary>The game if it exists, is unfinished and belongs to the current user.</summary>
    public static Result<LiveGame> FindOwned(ILiveGameStore store, ICurrentUser currentUser, string code)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<LiveGame>(LiveGameErrors.NotAuthorized);
        }

        var game = store.Find(code);
        return game is null || game.HostUserId != userId || game.Phase == LiveGamePhase.Finished
            ? Result.Failure<LiveGame>(LiveGameErrors.NotFound)
            : game;
    }
}

internal sealed class GetMyLiveGamesQueryHandler(
    ILiveGameStore store,
    ITvScreenStore tvStore,
    ICurrentUser currentUser
) : IQueryHandler<GetMyLiveGamesQuery, IReadOnlyList<MyLiveGameDto>>
{
    public Task<Result<IReadOnlyList<MyLiveGameDto>>> Handle(GetMyLiveGamesQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Task.FromResult(Result.Failure<IReadOnlyList<MyLiveGameDto>>(LiveGameErrors.NotAuthorized));
        }

        IReadOnlyList<MyLiveGameDto> games = store.All()
            .Where(g => g.HostUserId == userId && g.Phase != LiveGamePhase.Finished)
            .OrderByDescending(g => g.LastActivityAt)
            .Select(g => new MyLiveGameDto
            {
                Code = g.Code,
                QuizId = g.QuizId,
                QuizTitle = g.QuizTitle,
                Phase = g.Phase,
                PlayerCount = g.PlayerCount,
                LastActivityAt = g.LastActivityAt,
                TvPaired = tvStore.FindByGame(g.Code) is not null
            })
            .ToList();

        return Task.FromResult(Result.Success(games));
    }
}

internal sealed class GetLiveGameHostAccessQueryHandler(
    ILiveGameStore store,
    ICurrentUser currentUser
) : IQueryHandler<GetLiveGameHostAccessQuery, LiveGameHostAccessDto>
{
    public Task<Result<LiveGameHostAccessDto>> Handle(GetLiveGameHostAccessQuery query, CancellationToken cancellationToken = default)
    {
        var owned = MyLiveGames.FindOwned(store, currentUser, query.Code);
        Result<LiveGameHostAccessDto> result = owned.IsFailure
            ? Result.Failure<LiveGameHostAccessDto>(owned.ApplicationError)
            : new LiveGameHostAccessDto { Code = owned.Value.Code, QuizId = owned.Value.QuizId, HostKey = owned.Value.HostKey };
        return Task.FromResult(result);
    }
}

internal sealed class EndMyLiveGameCommandHandler(
    ILiveGameStore store,
    ICurrentUser currentUser,
    TimeProvider timeProvider
) : ICommandHandler<EndMyLiveGameCommand>
{
    public Task<Result> Handle(EndMyLiveGameCommand command, CancellationToken cancellationToken = default)
    {
        var owned = MyLiveGames.FindOwned(store, currentUser, command.Code);
        if (owned.IsFailure)
        {
            return Task.FromResult(Result.Failure(owned.ApplicationError));
        }

        owned.Value.Finish(timeProvider.GetUtcNow());
        return Task.FromResult(Result.Success());
    }
}
