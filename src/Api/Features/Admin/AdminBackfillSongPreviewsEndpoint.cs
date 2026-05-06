using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Songs.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminBackfillSongPreviewsEndpoint : ICarterModule
{
    public const string ModuleName = "AdminBackfillSongPreviews";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/admin/songs/backfill-previews", async (
                int? batchSize,
                ICommandHandler<BackfillSongPreviewsCommand, BackfillSongPreviewsResult> commandHandler) =>
            {
                var command = new BackfillSongPreviewsCommand
                {
                    BatchSize = batchSize
                };

                var result = await commandHandler.Handle(command).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Admin)
            .Produces<BackfillSongPreviewsResult>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
