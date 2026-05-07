using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Songs.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Songs;

public sealed class UpdateSongRequest
{
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required string Album { get; init; }
    public required int Year { get; init; }
    public string? PreviewUrl { get; init; }
}

public sealed class UpdateSongEndpoint : ICarterModule
{
    public const string ModuleName = "UpdateSong";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPut("api/songs/{id}",
                async (
                    Guid id,
                    UpdateSongRequest request,
                    ICommandHandler<UpdateSongCommand, SongDto> commandHandler
                ) =>
                {
                    var command = new UpdateSongCommand
                    {
                        Id = id,
                        Title = request.Title,
                        Artist = request.Artist,
                        Album = request.Album,
                        Year = request.Year,
                        PreviewUrl = request.PreviewUrl
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Songs)
            .Produces<SongDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}