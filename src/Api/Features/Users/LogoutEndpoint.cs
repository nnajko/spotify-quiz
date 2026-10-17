using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class LogoutRequest
{
    public required string RefreshToken { get; init; }
}

public sealed class LogoutEndpoint : ICarterModule
{
    public const string ModuleName = "LogoutUser";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users/logout",
                async (
                    LogoutRequest request,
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
            // The refresh token itself is the credential, so logout must work with an expired access token
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName(ModuleName);
    }
}