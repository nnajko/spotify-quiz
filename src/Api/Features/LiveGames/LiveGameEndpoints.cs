using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.LiveGames;
using Application.Features.LiveGames.Commands;
using Application.Features.LiveGames.Queries;

using Carter;

using Microsoft.AspNetCore.SignalR;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.LiveGames;

public sealed class CreateLiveGameRequest
{
    public required Guid QuizId { get; init; }
    public IReadOnlyList<string>? Teams { get; init; }

    /// <summary>Game extras; each one defaults to on when left out.</summary>
    public bool? GuessYear { get; init; }
    public bool? SpeedBonus { get; init; }
    public bool? DoubleFinal { get; init; }

    /// <summary>Ignored: the quiz decides how it's played. Accepted so older clients keep working.</summary>
    public LiveGameMode? Mode { get; init; }
}

public sealed class StartNextRoundRequest
{
    public required string HostKey { get; init; }
    public required Guid QuizId { get; init; }
}

public sealed class LiveGameEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/live-games",
                async (
                    CreateLiveGameRequest request,
                    ICommandHandler<CreateLiveGameCommand, CreatedLiveGameDto> handler
                ) =>
                {
                    var result = await handler.Handle(new CreateLiveGameCommand
                    {
                        QuizId = request.QuizId,
                        Teams = request.Teams,
                        Extras = new LiveGameExtras
                        {
                            GuessYear = request.GuessYear ?? true,
                            SpeedBonus = request.SpeedBonus ?? true,
                            DoubleFinal = request.DoubleFinal ?? true
                        },
                        Mode = request.Mode
                    }).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.LiveGames)
            .Produces<CreatedLiveGameDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("CreateLiveGame");

        app.MapPost("api/live-games/{code}/next-round",
                async (
                    string code,
                    StartNextRoundRequest request,
                    ICommandHandler<StartNextRoundCommand> handler,
                    ILiveGameStore store,
                    IHubContext<GameHub> hubContext
                ) =>
                {
                    var result = await handler.Handle(new StartNextRoundCommand
                    {
                        Code = code,
                        HostKey = request.HostKey,
                        QuizId = request.QuizId
                    }).ConfigureAwait(false);

                    if (result.IsFailure)
                    {
                        return result.ApplicationError == LiveGameErrors.NotFound
                            ? Results.NotFound(result.ApplicationError)
                            : Results.BadRequest(result.ApplicationError);
                    }

                    // Phones and a paired TV follow the game into the new round right away
                    if (store.Find(code) is { } game)
                    {
                        await GameHub.BroadcastAsync(hubContext.Clients, game).ConfigureAwait(false);
                    }

                    return Results.NoContent();
                })
            .WithTags(Tags.LiveGames)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .RequireAuthorization()
            .WithName("StartLiveGameNextRound");

        app.MapGet("api/live-games/{code}",
                async (string code, IQueryHandler<GetLiveGameInfoQuery, LiveGameInfoDto> handler) =>
                {
                    var result = await handler.Handle(new GetLiveGameInfoQuery { Code = code }).ConfigureAwait(false);
                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.LiveGames)
            .Produces<LiveGameInfoDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("GetLiveGameInfo");
    }
}
