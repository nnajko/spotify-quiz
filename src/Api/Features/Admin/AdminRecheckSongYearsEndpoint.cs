using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Songs.Commands;
using Application.Features.Songs.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminRecheckSongYearsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/songs/recheck-years")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        // Start the re-check (or attach to a running one). Returns the job status either way.
        group.MapPost("", async (
                ICommandHandler<RecheckSongYearsCommand, BackfillStatusDto> handler) =>
            {
                var result = await handler.Handle(new RecheckSongYearsCommand()).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<BackfillStatusDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminStartRecheckSongYears");

        // Polled by the admin tools page.
        group.MapGet("status", async (
                IQueryHandler<GetSongYearRecheckStatusQuery, SongYearRecheckStatusDto> handler) =>
            {
                var result = await handler.Handle(new GetSongYearRecheckStatusQuery()).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<SongYearRecheckStatusDto>()
            .WithName("AdminGetRecheckSongYearsStatus");
    }
}
