using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class ChangePasswordRequest
{
    public required string CurrentPassword { get; init; }
    public required string NewPassword { get; init; }
}

public sealed class ChangePasswordEndpoint : ICarterModule
{
    public const string ModuleName = "ChangePassword";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/users/change-password",
                async (
                    ChangePasswordRequest request,
                    ICommandHandler<ChangePasswordCommand> commandHandler
                ) =>
                {
                    var command = new ChangePasswordCommand
                    {
                        CurrentPassword = request.CurrentPassword,
                        NewPassword = request.NewPassword
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Users)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}
