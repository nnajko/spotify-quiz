using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.LiveGames;
using Application.Features.LiveGames.Commands;
using Application.Features.LiveGames.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.LiveGames;

public sealed class CreateLiveGameRequest
{
    public required Guid QuizId { get; init; }
    public IReadOnlyList<string>? Teams { get; init; }

    /// <summary>Game extras; each one defaults to on when left out.</summary>
    public bool? GuessYear { get; init; }
    public bool? SpeedBonus { get; init; }
    public bool? DoubleFinal { get; init; }

    /// <summary>"Classic" (default) or "Party". Trivia quizzes are always played as trivia.</summary>
    public LiveGameMode? Mode { get; init; }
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
                        Mode = request.Mode ?? LiveGameMode.Classic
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
