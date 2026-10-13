using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class ResetPasswordRequest
{
    public required string Token { get; init; }
    public required string NewPassword { get; init; }
}

public sealed class ResetPasswordEndpoint : ICarterModule
{
    public const string ModuleName = "ResetPassword";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users/reset-password",
                async (
                    ResetPasswordRequest request,
                    ICommandHandler<ResetPasswordCommand> commandHandler
                ) =>
                {
                    var command = new ResetPasswordCommand
                    {
                        Token = request.Token,
                        NewPassword = request.NewPassword
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(new { message = "Your password has been successfully reset." });
                })
            .WithTags(Tags.Users)
            .Produces(StatusCodes.Status200OK)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName(ModuleName);
    }
}