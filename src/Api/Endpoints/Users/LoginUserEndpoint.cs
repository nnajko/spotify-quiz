using Api.Common.Constants;
using Api.Contracts.Users;

using Application.Abstractions.Messaging;
using Application.Common.Models;
using Application.Features.Users.Commands;

using Carter;

using Domain.Common;

using SharedKernel;

namespace Api.Endpoints.Users;

internal sealed class LoginUserEndpoint : ICarterModule
{
    public const string ModuleName = "LoginUser";
    
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users/login", async (
                LoginUserRequest request,
                ICommandHandler<LoginUserCommand, Token> commandHandler) =>
            {
                var command = new LoginUserCommand { Email = request.Email, Password = request.Password };

                var result = await commandHandler.Handle(command).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(new TokenResponse
                    {
                        AccessToken = result.Value.AccessToken, RefreshToken = result.Value.RefreshToken,
                    });
            })
            .WithTags(Tags.Users)
            .Produces<TokenResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName(ModuleName);
    }
}