using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Songs.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Songs;

public sealed class GetSongsEndpoint : ICarterModule
{
    public const string ModuleName = "GetSongs";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/songs", async (
            IQueryHandler<GetSongsQuery, IReadOnlyList<SongDto>> queryHandler
        ) =>
        {
            var query = new GetSongsQuery();

            var result = await queryHandler.Handle(query).ConfigureAwait(false);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : Results.NotFound(result.ApplicationError);
        })
        .WithTags(Tags.Songs)
        .Produces<IReadOnlyList<SongDto>>()
        .Produces<ApplicationError>(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized)
        .RequireAuthorization("Admin")
        .WithName(ModuleName);
    }
}