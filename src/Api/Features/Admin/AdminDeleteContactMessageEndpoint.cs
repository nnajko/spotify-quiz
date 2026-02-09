using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Contact.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminDeleteContactMessageEndpoint : ICarterModule
{
    public const string ModuleName = "AdminDeleteContactMessage";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/admin/contact-messages/{id:guid}",
                async (
                    Guid id,
                    ICommandHandler<DeleteContactMessageCommand> commandHandler,
                    CancellationToken cancellationToken) =>
                {
                    var command = new DeleteContactMessageCommand { Id = id };
                    var result = await commandHandler.Handle(command, cancellationToken).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Admin)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status403Forbidden)
            .RequireAuthorization("Admin")
            .WithName(ModuleName);
    }
}
