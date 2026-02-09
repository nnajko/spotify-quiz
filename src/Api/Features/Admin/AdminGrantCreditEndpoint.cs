using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Credits.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminGrantCreditEndpoint : ICarterModule
{
    public const string ModuleName = "AdminGrantCredit";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/admin/credits/grant", async (
                AdminGrantCreditRequest request,
                ICommandHandler<AdminGrantCreditCommand, AdminGrantCreditResponse> commandHandler) =>
            {
                var command = new AdminGrantCreditCommand
                {
                    UserId = request.UserId
                };

                var result = await commandHandler.Handle(command).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Admin)
            .Produces<AdminGrantCreditResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}

/// <summary>
/// Request body for granting a credit to a user.
/// </summary>
public sealed record AdminGrantCreditRequest
{
    public required Guid UserId { get; init; }
}
