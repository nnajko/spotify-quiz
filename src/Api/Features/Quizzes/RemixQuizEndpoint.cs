using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class RemixQuizEndpoint : ICarterModule
{
    public const string ModuleName = "RemixQuiz";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/quizzes/{id:guid}/remix",
                async (
                    Guid id,
                    ICommandHandler<RemixQuizCommand, RemixQuizResultDto> commandHandler
                ) =>
                {
                    var result = await commandHandler.Handle(new RemixQuizCommand { QuizId = id }).ConfigureAwait(false);

                    if (result.IsFailure)
                    {
                        return result.ApplicationError.Code switch
                        {
                            "Quiz.NotFound" => Results.NotFound(result.ApplicationError),
                            "Quiz.RemixRateLimited" => Results.Json(result.ApplicationError, statusCode: StatusCodes.Status429TooManyRequests),
                            _ => Results.BadRequest(result.ApplicationError)
                        };
                    }

                    return Results.Ok(result.Value);
                })
            .WithTags(Tags.Quizzes)
            .Produces<RemixQuizResultDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces<ApplicationError>(StatusCodes.Status429TooManyRequests)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}
