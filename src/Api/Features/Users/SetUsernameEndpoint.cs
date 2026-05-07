using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class SetUsernameRequest
{
    public string? Username { get; init; }
}

public sealed class SetUsernameEndpoint : ICarterModule
{
    public const string ModuleName = "SetUsername";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/users/me/username", async (
                SetUsernameRequest request,
                ICommandHandler<SetUsernameCommand> handler) =>
            {
                var command = new SetUsernameCommand { Username = request.Username };
                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.NoContent();
            })
            .WithTags(Tags.Users)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}
