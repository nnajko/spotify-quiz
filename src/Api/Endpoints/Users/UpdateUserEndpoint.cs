using Api.Common.Constants;
using Api.Contracts.Users;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Endpoints.Users;

internal sealed class UpdateUserEndpoint : ICarterModule
{
    public const string ModuleName = "UpdateUser";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/users/{id}",
                async (
                    Guid id,
                    UpdateUserRequest request,
                    ICommandHandler<UpdateUserCommand, UserDto> commandHandler
                ) =>
                {
                    var command = new UpdateUserCommand
                    {
                        Id = id,
                        FirstName = request.FirstName,
                        LastName = request.LastName
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Users)
            .Produces<UserDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName(ModuleName);
    }
}
