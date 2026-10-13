using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.Models;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class LoginRequest
{
    public required string Email { get; set; }
    public required string Password { get; set; }
}

public sealed class TokenResponse
{
    public required string AccessToken { get; init; }
    public required string RefreshToken { get; init; }
}

public sealed class LoginEndpoint : ICarterModule
{
    public const string ModuleName = "LoginUser";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users/login", async (
                LoginRequest request,
                ICommandHandler<LoginUserCommand, Token> commandHandler) =>
            {
                var command = new LoginUserCommand { Email = request.Email, Password = request.Password };

                var result = await commandHandler.Handle(command).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(new TokenResponse
                    {
                        AccessToken = result.Value.AccessToken,
                        RefreshToken = result.Value.RefreshToken
                    });
            })
            .WithTags(Tags.Users)
            .Produces<TokenResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName(ModuleName);
    }
}