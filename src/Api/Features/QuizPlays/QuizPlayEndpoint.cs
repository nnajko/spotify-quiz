using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.QuizPlays.Commands;
using Application.Features.QuizPlays.Queries;

using Carter;

using Domain.Entities;

using SharedKernel;

namespace Api.Features.QuizPlays;

public sealed class StartQuizPlayRequest
{
    /// <summary>"solo" or "hosted". Defaults to solo if omitted/unrecognized.</summary>
    public string? Mode { get; init; }
}

public sealed class QuizPlayEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Anonymous-allowed: matches the public play page.
        app.MapPost("api/quizzes/{id:guid}/plays/start", async (
                Guid id,
                StartQuizPlayRequest? request,
                ICommandHandler<StartQuizPlayCommand, QuizPlaySessionDto> handler) =>
            {
                var mode = string.Equals(request?.Mode, "hosted", StringComparison.OrdinalIgnoreCase)
                    ? QuizPlayMode.Hosted
                    : QuizPlayMode.Solo;

                var result = await handler.Handle(new StartQuizPlayCommand
                {
                    QuizId = id,
                    Mode = mode
                }).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizPlaySessionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("StartQuizPlay");

        app.MapPost("api/quizzes/plays/{sessionId:guid}/complete", async (
                Guid sessionId,
                ICommandHandler<CompleteQuizPlayCommand> handler) =>
            {
                var result = await handler.Handle(new CompleteQuizPlayCommand { SessionId = sessionId }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.NoContent();
            })
            .WithTags(Tags.Quizzes)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("CompleteQuizPlay");

        // Auth required + owner-or-admin check inside the handler.
        app.MapGet("api/quizzes/{id:guid}/analytics", async (
                Guid id,
                IQueryHandler<GetQuizAnalyticsQuery, QuizAnalyticsDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetQuizAnalyticsQuery { QuizId = id }, cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizAnalyticsDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("GetQuizAnalytics");
    }
}
