using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.Models;
using Application.Features.Trivia.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class GenerateTriviaQuizRequest
{
    public required string Topic { get; init; }

    /// <summary>"Festive", "Classic" (default) or "Nerdy".</summary>
    public string? Style { get; init; }

    /// <summary>"Short" (10), "Medium" (15) or "Long" (25) questions.</summary>
    public string? Length { get; init; }

    /// <summary>Optional season slug, e.g. "julquiz".</summary>
    public string? Theme { get; init; }
}

public sealed class GenerateTriviaQuizResponse
{
    public required string Identifier { get; init; }
    public Guid? QuizId { get; init; }
}

public sealed class GenerateTriviaQuizEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/quizzes/generate-trivia", async (
                GenerateTriviaQuizRequest request,
                ICommandHandler<GenerateTriviaQuizCommand, JobInstance> handler) =>
            {
                var result = await handler.Handle(new GenerateTriviaQuizCommand
                {
                    Topic = request.Topic ?? string.Empty,
                    Style = GenerateQuizEndpoint.ParseStyle(request.Style),
                    Length = GenerateQuizEndpoint.ParseLength(request.Length),
                    Theme = request.Theme
                }, CancellationToken.None).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(new GenerateTriviaQuizResponse { Identifier = result.Value.Identifier, QuizId = result.Value.QuizId });
            })
            .WithTags(Tags.Quizzes)
            .Produces<GenerateTriviaQuizResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("GenerateTriviaQuiz");
    }
}
