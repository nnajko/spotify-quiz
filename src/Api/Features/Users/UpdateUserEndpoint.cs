using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class UpdateUserRequest
{
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public string? LanguagePreference { get; init; }
}

public sealed class UpdateUserEndpoint : ICarterModule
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
                        LastName = request.LastName,
                        LanguagePreference = request.LanguagePreference
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Users)
            .Produces<UserDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}