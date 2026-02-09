using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class UpdateQuizVisibilityRequest
{
    public required bool IsPublic { get; init; }
}

public sealed class UpdateQuizVisibilityEndpoint : ICarterModule
{
    public const string ModuleName = "UpdateQuizVisibility";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/quizzes/{id}/visibility",
                async (
                    Guid id,
                    UpdateQuizVisibilityRequest request,
                    ICommandHandler<UpdateQuizVisibilityCommand, QuizVisibilityDto> commandHandler
                ) =>
                {
                    var command = new UpdateQuizVisibilityCommand
                    {
                        QuizId = id,
                        IsPublic = request.IsPublic
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    if (result.IsFailure)
                    {
                        return result.ApplicationError.Code switch
                        {
                            "Quiz.NotFound" => Results.NotFound(result.ApplicationError),
                            "Quiz.NotAuthorized" => Results.Forbid(),
                            _ => Results.BadRequest(result.ApplicationError)
                        };
                    }

                    return Results.Ok(result.Value);
                })
            .WithTags(Tags.Quizzes)
            .Produces<QuizVisibilityDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
