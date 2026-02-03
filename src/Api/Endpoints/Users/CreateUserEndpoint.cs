using Api.Common.Constants;
using Api.Contracts.Users;

using Application.Abstractions.Messaging;
using Application.Features.Users.Commands;

using Carter;

using Domain.Common;
using Domain.Entities;

using SharedKernel;

namespace Api.Endpoints.Users;

internal sealed class CreateUserEndpoint : ICarterModule
{
    public const string ModuleName = "CreateUser";
    
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/users",
                async (
                    CreateUserRequest request,
                    ICommandHandler<CreateUserCommand, User> commandHandler
                ) =>
                {
                    var query = new CreateUserCommand
                    {
                        Email = request.Email,
                        FirstName = request.FirstName,
                        LastName = request.LastName,
                        Password = request.Password
                    };

                    var result = await commandHandler.Handle(query).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value.Id); //Results.CreatedAtRoute(GetUserEndpoint.ModuleName, new { result.Value.Id }, result.Value);
                })
            .WithTags(Tags.Users)
            .Produces<UserResponse>(StatusCodes.Status201Created)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName(ModuleName);
    }
}