using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Stats.Queries;

using Carter;

namespace Api.Features.Stats;

public sealed class PublicStatsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/stats/public", async (
                IQueryHandler<GetPublicStatsQuery, PublicStatsDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetPublicStatsQuery(), cancellationToken).ConfigureAwait(false);
                return Results.Ok(result.Value);
            })
            .WithTags(Tags.Stats)
            .Produces<PublicStatsDto>()
            .AllowAnonymous()
            .WithName("GetPublicStats");
    }
}
