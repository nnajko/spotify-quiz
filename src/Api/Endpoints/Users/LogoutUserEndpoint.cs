using Api.Common.Constants;
using Api.Contracts.Users;

using Application.Abstractions.Messaging;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Endpoints.Users;

internal sealed class LogoutUserEndpoint : ICarterModule
{
    public const string ModuleName = "LogoutUser";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users/logout",
                async (
                    LogoutUserRequest request,
                    ICommandHandler<LogoutUserCommand> commandHandler
                ) =>
                {
                    var command = new LogoutUserCommand
                    {
                        RefreshToken = request.RefreshToken
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Users)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName(ModuleName);
    }
}
