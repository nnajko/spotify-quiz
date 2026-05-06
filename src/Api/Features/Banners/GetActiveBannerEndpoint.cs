using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Banners.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Banners;

public sealed class GetActiveBannerEndpoint : ICarterModule
{
    public const string ModuleName = "GetActiveBanner";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/banners/active", async (
                IQueryHandler<GetActiveBannerQuery, BannerDto?> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetActiveBannerQuery(), cancellationToken).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Banners)
            .Produces<BannerDto?>()
            .WithName(ModuleName);
    }
}
