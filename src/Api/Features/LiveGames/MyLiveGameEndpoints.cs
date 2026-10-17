using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.LiveGames;
using Application.Features.LiveGames.MyGames;

using Carter;

using Microsoft.AspNetCore.SignalR;

using SharedKernel;

namespace Api.Features.LiveGames;

/// <summary>The signed-in host's unfinished live games: list, resume on another device, end.</summary>
public sealed class MyLiveGameEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/live-games/mine",
                async (IQueryHandler<GetMyLiveGamesQuery, IReadOnlyList<MyLiveGameDto>> handler) =>
                {
                    var result = await handler.Handle(new GetMyLiveGamesQuery()).ConfigureAwait(false);
                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.LiveGames)
            .Produces<IReadOnlyList<MyLiveGameDto>>()
            .RequireAuthorization()
            .WithName("GetMyLiveGames");

        // POST so the key is never cached or prefetched; the security headers add no-store too.
        app.MapPost("api/live-games/{code}/host-key",
                async (string code, IQueryHandler<GetLiveGameHostAccessQuery, LiveGameHostAccessDto> handler) =>
                {
                    var result = await handler.Handle(new GetLiveGameHostAccessQuery { Code = code }).ConfigureAwait(false);
                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.LiveGames)
            .Produces<LiveGameHostAccessDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .RequireAuthorization()
            .RequireRateLimiting("authenticated")
            .WithName("GetLiveGameHostAccess");

        app.MapPost("api/live-games/{code}/end",
                async (
                    string code,
                    ICommandHandler<EndMyLiveGameCommand> handler,
                    ILiveGameStore store,
                    IHubContext<GameHub> hubContext
                ) =>
                {
                    var result = await handler.Handle(new EndMyLiveGameCommand { Code = code }).ConfigureAwait(false);
                    if (result.IsFailure)
                    {
                        return Results.NotFound(result.ApplicationError);
                    }

                    // Tell connected players and a paired TV that the game is over.
                    if (store.Find(code) is { } game)
                    {
                        await GameHub.BroadcastAsync(hubContext.Clients, game).ConfigureAwait(false);
                    }

                    return Results.NoContent();
                })
            .WithTags(Tags.LiveGames)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .RequireAuthorization()
            .WithName("EndMyLiveGame");
    }
}
