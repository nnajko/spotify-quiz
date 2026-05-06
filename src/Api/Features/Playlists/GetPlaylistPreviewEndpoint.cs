using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Playlists.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Playlists;

public sealed class GetPlaylistPreviewEndpoint : ICarterModule
{
    public const string ModuleName = "GetPlaylistPreview";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/playlists/preview", async (
                string url,
                IQueryHandler<GetPlaylistPreviewQuery, PlaylistPreviewDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetPlaylistPreviewQuery { Url = url }, cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Playlists)
            .Produces<PlaylistPreviewDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}
