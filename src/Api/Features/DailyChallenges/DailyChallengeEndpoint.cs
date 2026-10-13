using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.DailyChallenges.Commands;
using Application.Features.DailyChallenges.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.DailyChallenges;

public sealed class SubmitDailyGuessRequest
{
    /// <summary>Anonymous players' browser id. Ignored for logged-in players.</summary>
    public string? PlayerKey { get; init; }
    public int Position { get; init; }
    public string? Artist { get; init; }
    public string? Title { get; init; }
}

public sealed class DailyChallengeEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Public: anonymous players identify themselves with a random key kept in their browser.
        app.MapGet("api/daily/today", async (
                string? playerKey,
                IQueryHandler<GetDailyChallengeQuery, DailyChallengeDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetDailyChallengeQuery(playerKey), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Daily)
            .Produces<DailyChallengeDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("GetDailyChallenge");

        app.MapPost("api/daily/today/guesses", async (
                SubmitDailyGuessRequest request,
                ICommandHandler<SubmitDailyGuessCommand, DailyGuessResultDto> handler) =>
            {
                var result = await handler.Handle(new SubmitDailyGuessCommand
                {
                    PlayerKey = request.PlayerKey,
                    Position = request.Position,
                    Artist = request.Artist,
                    Title = request.Title
                }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Daily)
            .Produces<DailyGuessResultDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("SubmitDailyGuess");

        // Logged-in players' stats are stored server-side; anonymous players keep theirs locally.
        app.MapGet("api/daily/stats", async (
                IQueryHandler<GetDailyStatsQuery, DailyStatsDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetDailyStatsQuery(), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Daily)
            .Produces<DailyStatsDto>()
            .RequireAuthorization()
            .WithName("GetDailyStats");

        var admin = app.MapGroup("api/admin/daily")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        admin.MapGet("", async (
                IQueryHandler<AdminGetDailyChallengesQuery, IReadOnlyList<AdminDailyChallengeDayDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new AdminGetDailyChallengesQuery(), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<IReadOnlyList<AdminDailyChallengeDayDto>>()
            .WithName("AdminGetDailyChallenges");

        admin.MapPut("{date}", async (
                DateOnly date,
                AdminSetDailyChallengeRequest request,
                ICommandHandler<AdminSetDailyChallengeCommand> handler) =>
            {
                var result = await handler.Handle(new AdminSetDailyChallengeCommand
                {
                    Date = date,
                    SongIds = request.SongIds ?? []
                }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminSetDailyChallenge");

        admin.MapDelete("{date}", async (
                DateOnly date,
                ICommandHandler<AdminClearDailyChallengeCommand> handler) =>
            {
                var result = await handler.Handle(new AdminClearDailyChallengeCommand(date)).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminClearDailyChallenge");
    }
}

public sealed class AdminSetDailyChallengeRequest
{
    public IReadOnlyList<Guid>? SongIds { get; init; }
}
