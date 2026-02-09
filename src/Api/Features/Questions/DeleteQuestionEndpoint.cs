using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Questions.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Questions;

public sealed class DeleteQuestionEndpoint : ICarterModule
{
    public const string ModuleName = "DeleteQuestion";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/questions/{id}",
                async (
                    Guid id,
                    ICommandHandler<DeleteQuestionCommand> commandHandler
                ) =>
                {
                    var command = new DeleteQuestionCommand { Id = id };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Questions)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}