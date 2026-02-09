using Api.Common.Constants;

using Application.Common.Interfaces;

using Carter;

using Microsoft.AspNetCore.Mvc;

namespace Api.Features.Payments;

public sealed class StripeWebhookEndpoint : ICarterModule
{
    public const string ModuleName = "StripeWebhook";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/payments/webhook", async (
                HttpRequest request,
                IPaymentService paymentService,
                CancellationToken cancellationToken) =>
            {
                // Read the raw body
                using var reader = new StreamReader(request.Body);
                var payload = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);

                // Get the Stripe signature header
                var signature = request.Headers["Stripe-Signature"].FirstOrDefault();
                if (string.IsNullOrEmpty(signature))
                {
                    return Results.BadRequest("Missing Stripe-Signature header");
                }

                var result = await paymentService
                    .ProcessWebhookAsync(payload, signature, cancellationToken)
                    .ConfigureAwait(false);

                if (result.IsFailure)
                {
                    return Results.BadRequest(result.ApplicationError);
                }

                // Always return 200 to acknowledge receipt
                // Stripe will retry on non-2xx responses
                return Results.Ok(new { received = true });
            })
            .WithTags(Tags.Payments)
            .AllowAnonymous()
            .WithName(ModuleName);
    }
}
