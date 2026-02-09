using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Songs.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Songs;

public sealed class GetSongEndpoint : ICarterModule
{
    public const string ModuleName = "GetSong";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/songs/{id}", async (
            Guid id,
            IQueryHandler<GetSongQuery, SongDto> queryHandler
        ) =>
        {
            var query = new GetSongQuery { Id = id };

            var result = await queryHandler.Handle(query).ConfigureAwait(false);
            return result.IsSuccess
                ? Results.Ok(result.Value)
                : Results.NotFound(result.ApplicationError);
        })
        .WithTags(Tags.Songs)
        .Produces<SongDto>()
        .Produces<ApplicationError>(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status401Unauthorized)
        .RequireAuthorization("Admin")
        .WithName(ModuleName);
    }
}