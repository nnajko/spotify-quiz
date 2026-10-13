using Api.Common.Constants;

using Application.Common.Interfaces;

using Carter;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.Payments;

public sealed class CreateCheckoutSessionRequest
{
    public required string PackageId { get; init; }

    /// <summary>
    /// The buyer agrees to immediate delivery and acknowledges losing the right of withdrawal.
    /// Required: without it the credits could be cancelled within 14 days after use.
    /// </summary>
    public bool AcceptedWithdrawalWaiver { get; init; }
}

public sealed class CreateCheckoutSessionResponse
{
    public required string SessionId { get; init; }
    public required Uri Url { get; init; }
}

public sealed class CreateCheckoutSessionEndpoint : ICarterModule
{
    public const string ModuleName = "CreateCheckoutSession";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/payments/checkout", async (
                CreateCheckoutSessionRequest request,
                IPaymentService paymentService,
                ICurrentUser currentUser,
                CancellationToken cancellationToken) =>
            {
                if (currentUser.UserId is null)
                {
                    return Results.Unauthorized();
                }

                if (!request.AcceptedWithdrawalWaiver)
                {
                    return Results.BadRequest(PaymentErrors.WithdrawalWaiverRequired);
                }

                var result = await paymentService
                    .CreateCheckoutSessionAsync(currentUser.UserId.Value, request.PackageId, DateTimeOffset.UtcNow, cancellationToken)
                    .ConfigureAwait(false);

                if (result.IsFailure)
                {
                    return Results.BadRequest(result.ApplicationError);
                }

                var response = new CreateCheckoutSessionResponse
                {
                    SessionId = result.Value.SessionId,
                    Url = result.Value.Url
                };

                return Results.Ok(response);
            })
            .WithTags(Tags.Payments)
            .Produces<CreateCheckoutSessionResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}