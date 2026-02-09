using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class DeleteUserEndpoint : ICarterModule
{
    public const string ModuleName = "DeleteUser";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/users/{id}",
                async (
                    Guid id,
                    ICommandHandler<DeleteUserCommand> commandHandler
                ) =>
                {
                    var command = new DeleteUserCommand { Id = id };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Users)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}