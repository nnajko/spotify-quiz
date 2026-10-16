using Application.Abstractions.Messaging;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.LiveGames.Queries;

/// <summary>Public lookup used by the join page to check a code before asking for a nickname.</summary>
public sealed record GetLiveGameInfoQuery : IQuery<LiveGameInfoDto>
{
    public required string Code { get; init; }
}

internal sealed class GetLiveGameInfoQueryHandler(ILiveGameStore store) : IQueryHandler<GetLiveGameInfoQuery, LiveGameInfoDto>
{
    public Task<Result<LiveGameInfoDto>> Handle(GetLiveGameInfoQuery query, CancellationToken cancellationToken = default)
    {
        var game = store.Find(query.Code);
        if (game is null)
        {
            return Task.FromResult(Result.Failure<LiveGameInfoDto>(LiveGameErrors.NotFound));
        }

        var playerCount = game.PlayerCount;
        Result<LiveGameInfoDto> result = new LiveGameInfoDto
        {
            Code = game.Code,
            QuizTitle = game.QuizTitle,
            AcceptingPlayers = game.Phase != LiveGamePhase.Finished && playerCount < LiveGame.MaxPlayers,
            PlayerCount = playerCount,
            Teams = game.Teams,
            Extras = game.Extras,
            Mode = game.Mode
        };
        return Task.FromResult(result);
    }
}
