using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.AdminStats.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

/// <summary>Key numbers for the admin overview and the sidebar badges.</summary>
public sealed class AdminStatsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapGet("stats", async (
                int? days,
                IQueryHandler<GetAdminStatsQuery, AdminStatsDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler
                    .Handle(new GetAdminStatsQuery { Days = days ?? 30 }, cancellationToken)
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<AdminStatsDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminGetStats");

        group.MapGet("badges", async (
                IQueryHandler<GetAdminBadgesQuery, AdminBadgesDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler
                    .Handle(new GetAdminBadgesQuery(), cancellationToken)
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<AdminBadgesDto>()
            .WithName("AdminGetBadges");
    }
}
