using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminUnpublishQuizEndpoint : ICarterModule
{
    public const string ModuleName = "AdminUnpublishQuiz";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/admin/quizzes/{id}/unpublish",
                async (
                    Guid id,
                    ICommandHandler<UnpublishQuizCommand, QuizUnpublishDto> commandHandler
                ) =>
                {
                    var command = new UnpublishQuizCommand
                    {
                        QuizId = id
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    if (result.IsFailure)
                    {
                        return result.ApplicationError.Code switch
                        {
                            "Quiz.NotFound" => Results.NotFound(result.ApplicationError),
                            "Quiz.NotAuthorized" => Results.Conflict(result.ApplicationError),
                            _ => Results.BadRequest(result.ApplicationError)
                        };
                    }

                    return Results.Ok(result.Value);
                })
            .WithTags(Tags.Admin)
            .Produces<QuizUnpublishDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces<ApplicationError>(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
