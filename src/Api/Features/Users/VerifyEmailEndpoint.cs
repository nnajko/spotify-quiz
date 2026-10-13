using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class VerifyEmailRequest
{
    public required string Token { get; init; }
}

public sealed class VerifyEmailEndpoint : ICarterModule
{
    public const string ModuleName = "VerifyEmail";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users/verify-email",
                async (
                    VerifyEmailRequest request,
                    ICommandHandler<VerifyEmailCommand> commandHandler
                ) =>
                {
                    var command = new VerifyEmailCommand
                    {
                        Token = request.Token
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(new { message = "Your email has been verified successfully." });
                })
            .WithTags(Tags.Users)
            .Produces(StatusCodes.Status200OK)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName(ModuleName);
    }
}