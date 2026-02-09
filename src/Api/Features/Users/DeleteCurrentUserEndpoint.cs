using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class DeleteCurrentUserEndpoint : ICarterModule
{
    public const string ModuleName = "DeleteCurrentUser";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/users/me",
                async (
                    ICurrentUser currentUser,
                    ICommandHandler<DeleteUserCommand> commandHandler
                ) =>
                {
                    if (!currentUser.UserId.HasValue)
                    {
                        return Results.Unauthorized();
                    }

                    var command = new DeleteUserCommand { Id = currentUser.UserId.Value };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Users)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}
