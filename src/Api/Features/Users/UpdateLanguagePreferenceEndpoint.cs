using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Features.Users.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class UpdateLanguagePreferenceRequest
{
    public required string Language { get; init; }
}

public sealed class UpdateLanguagePreferenceEndpoint : ICarterModule
{
    public const string ModuleName = "UpdateLanguagePreference";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPatch("api/users/me/language",
                async (
                    UpdateLanguagePreferenceRequest request,
                    ICurrentUser currentUser,
                    ICommandHandler<UpdateLanguagePreferenceCommand> commandHandler
                ) =>
                {
                    if (!currentUser.UserId.HasValue)
                    {
                        return Results.Unauthorized();
                    }

                    var command = new UpdateLanguagePreferenceCommand
                    {
                        UserId = currentUser.UserId.Value,
                        Language = request.Language
                    };

                    var result = await commandHandler.Handle(command).ConfigureAwait(false);

                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Users)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .RequireAuthorization()
            .WithName(ModuleName);
    }
}