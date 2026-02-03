using Api.Common.Constants;
using Api.Contracts.Songs;

using Application.Abstractions.Messaging;
using Application.Features.Songs.Commands;

using Carter;

using Domain.Common;
using Domain.Entities;

using SharedKernel;

namespace Api.Endpoints.Songs;

internal sealed class CreateSongEndpoint : ICarterModule
{
    public const string ModuleName = "CreateSong";
    
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/songs", async (
                string identifier,
                ICommandHandler<CreateSongCommand, Song> commandHandler
            ) =>
            {
                var command = new CreateSongCommand { Identifier = identifier };

                var result = await commandHandler.Handle(command, CancellationToken.None).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(new SongResponse
                    {
                        Id = result.Value.Id,
                        Identifier = result.Value.Identifier,
                        Title = result.Value.Title,
                        Artist = result.Value.Artist,
                        Year = result.Value.Year,
                        Album = result.Value.Album,
                        CreatedOnUtc = result.Value.Created,
                        CreatedBy = result.Value.CreatedBy ?? "Unknown",
                        ModifiedOnUtc = result.Value.LastModified,
                        ModifiedBy = result.Value.LastModifiedBy
                    });
            })
            .WithTags(Tags.Songs)
            .Produces<Song>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName(ModuleName);
    }
}