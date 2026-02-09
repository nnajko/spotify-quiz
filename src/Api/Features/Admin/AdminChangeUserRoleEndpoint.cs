using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Users.Commands;

using Carter;

using Domain.Enums;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminChangeUserRoleEndpoint : ICarterModule
{
    public const string ModuleName = "AdminChangeUserRole";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/admin/users/{id}/role", async (
                Guid id,
                AdminChangeUserRoleRequest request,
                ICommandHandler<AdminChangeUserRoleCommand, AdminChangeUserRoleResponse> commandHandler) =>
            {
                var command = new AdminChangeUserRoleCommand
                {
                    UserId = id,
                    NewRole = request.Role
                };

                var result = await commandHandler.Handle(command).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Admin)
            .Produces<AdminChangeUserRoleResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}

/// <summary>
/// Request body for changing a user's role.
/// </summary>
public sealed record AdminChangeUserRoleRequest
{
    /// <summary>
    /// The new role for the user.
    /// </summary>
    public required UserRole Role { get; init; }
}
