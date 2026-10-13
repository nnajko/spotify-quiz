using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.QuizScores.Commands;
using Application.Features.QuizScores.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.QuizScores;

public sealed class SubmitQuizScoreRequest
{
    /// <summary>Raw answers keyed by question id, exactly as entered during play.</summary>
    public IReadOnlyDictionary<Guid, QuizScoreAnswer>? Answers { get; init; }
}

public sealed class QuizLeaderboardEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Anonymous allowed: anonymous players get their score and rank but aren't listed.
        app.MapPost("api/quizzes/{id:guid}/scores", async (
                Guid id,
                SubmitQuizScoreRequest request,
                ICommandHandler<SubmitQuizScoreCommand, QuizScoreResultDto> handler) =>
            {
                var result = await handler.Handle(new SubmitQuizScoreCommand
                {
                    QuizId = id,
                    Answers = request.Answers ?? new Dictionary<Guid, QuizScoreAnswer>()
                }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizScoreResultDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("SubmitQuizScore");

        app.MapGet("api/quizzes/{id:guid}/leaderboard", async (
                Guid id,
                IQueryHandler<GetQuizLeaderboardQuery, QuizLeaderboardDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetQuizLeaderboardQuery(id), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizLeaderboardDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("GetQuizLeaderboard");
    }
}
