using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class DeleteQuizEndpoint : ICarterModule
{
    public const string ModuleName = "DeleteQuiz";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/quizzes/{id}",
                async (
                    Guid id,
                    ICommandHandler<DeleteQuizCommand> commandHandler
                ) =>
                {
                    var command = new DeleteQuizCommand { Id = id };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Quizzes)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}