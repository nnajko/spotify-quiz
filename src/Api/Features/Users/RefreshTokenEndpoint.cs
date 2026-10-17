using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.Models;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class RefreshTokenRequest
{
    public required string RefreshToken { get; init; }
}

public sealed class RefreshTokenEndpoint : ICarterModule
{
    public const string ModuleName = "LoginUserWithRefreshToken";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users/refresh-token", async (
                RefreshTokenRequest request,
                ICommandHandler<LoginUserWithRefreshTokenCommand, Token> commandHandler) =>
            {
                // Read from the body, not the query string, so the token doesn't end up in access logs
                var command = new LoginUserWithRefreshTokenCommand { RefreshToken = request.RefreshToken };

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