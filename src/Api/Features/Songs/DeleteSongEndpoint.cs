using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Songs.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Songs;

public sealed class DeleteSongEndpoint : ICarterModule
{
    public const string ModuleName = "DeleteSong";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/songs/{id}",
                async (
                    Guid id,
                    ICommandHandler<DeleteSongCommand> commandHandler
                ) =>
                {
                    var command = new DeleteSongCommand { Id = id };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Songs)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}