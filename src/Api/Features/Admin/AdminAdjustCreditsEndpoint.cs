using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Credits.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminAdjustCreditsEndpoint : ICarterModule
{
    public const string ModuleName = "AdminAdjustCredits";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/admin/credits/adjust", async (
                AdminAdjustCreditsRequest request,
                ICommandHandler<AdminAdjustCreditsCommand, AdminAdjustCreditsResponse> commandHandler) =>
            {
                var command = new AdminAdjustCreditsCommand
                {
                    UserId = request.UserId,
                    Amount = request.Amount,
                    Mode = request.Mode
                };

                var result = await commandHandler.Handle(command).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Admin)
            .Produces<AdminAdjustCreditsResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}

/// <summary>
/// Request body for adjusting a user's credits.
/// </summary>
public sealed record AdminAdjustCreditsRequest
{
    /// <summary>
    /// The user ID to adjust credits for.
    /// </summary>
    public required Guid UserId { get; init; }
    
    /// <summary>
    /// The amount to set or adjust by.
    /// When Mode is Set: the absolute value to set credits to.
    /// When Mode is Adjust: the delta to add (positive) or remove (negative).
    /// </summary>
    public required int Amount { get; init; }
    
    /// <summary>
    /// The adjustment mode: Set for absolute value, Adjust for delta.
    /// </summary>
    public required CreditAdjustmentMode Mode { get; init; }
}
