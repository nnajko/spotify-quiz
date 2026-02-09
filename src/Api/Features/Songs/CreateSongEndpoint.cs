using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Songs.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Songs;

public sealed class CreateSongEndpoint : ICarterModule
{
    public const string ModuleName = "CreateSong";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/songs", async (
                string identifier,
                ICommandHandler<CreateSongCommand, SongDto> commandHandler
            ) =>
            {
                var command = new CreateSongCommand { Identifier = identifier };

                var result = await commandHandler.Handle(command, CancellationToken.None).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Songs)
            .Produces<SongDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}