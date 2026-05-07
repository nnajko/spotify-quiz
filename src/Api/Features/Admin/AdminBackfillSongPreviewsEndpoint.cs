using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Songs.Commands;
using Application.Features.Songs.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminBackfillSongPreviewsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/songs/backfill-previews")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        // Start the backfill (or no-op if one is already running). Returns current status either way.
        group.MapPost("", async (
                ICommandHandler<BackfillSongPreviewsCommand, BackfillStatusDto> handler) =>
            {
                var result = await handler.Handle(new BackfillSongPreviewsCommand()).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<BackfillStatusDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminStartBackfillSongPreviews");

        // Polled by the admin UI while the job runs.
        group.MapGet("status", async (
                IQueryHandler<GetBackfillStatusQuery, BackfillStatusDto> handler) =>
            {
                var result = await handler.Handle(new GetBackfillStatusQuery()).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<BackfillStatusDto>()
            .WithName("AdminGetBackfillSongPreviewsStatus");
    }
}
