using Api.Common.Constants;

using Application.Common.Interfaces;

using Carter;

namespace Api.Features.Payments;

public sealed class CreditPackagesResponse
{
    public required IReadOnlyList<CreditPackage> Packages { get; init; }
    public required string PublishableKey { get; init; }
}

public sealed class GetCreditPackagesEndpoint : ICarterModule
{
    public const string ModuleName = "GetCreditPackages";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/payments/packages", (IPaymentService paymentService) =>
            {
                var packages = paymentService.GetCreditPackages();
                var publishableKey = paymentService.GetPublishableKey();

                var response = new CreditPackagesResponse
                {
                    Packages = packages,
                    PublishableKey = publishableKey
                };

                return Results.Ok(response);
            })
            .WithTags(Tags.Payments)
            .Produces<CreditPackagesResponse>()
            .AllowAnonymous()
            .WithName(ModuleName);
    }
}
