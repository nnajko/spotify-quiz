using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Sections.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Sections;

public sealed class DeleteSectionEndpoint : ICarterModule
{
    public const string ModuleName = "DeleteSection";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/sections/{id}",
                async (
                    Guid id,
                    ICommandHandler<DeleteSectionCommand> commandHandler
                ) =>
                {
                    var command = new DeleteSectionCommand { Id = id };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.NotFound(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Sections)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}