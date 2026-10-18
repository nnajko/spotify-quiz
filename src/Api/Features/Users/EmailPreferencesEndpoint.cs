using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Users;

using Carter;

using SharedKernel;

namespace Api.Features.Users;

public sealed class UpdateEmailPreferencesRequest
{
    public required bool QuizReady { get; init; }

    public bool? News { get; init; }
}

public sealed class EmailPreferencesEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/users/me/email-preferences",
                async (IQueryHandler<GetEmailPreferencesQuery, EmailPreferencesDto> handler) =>
                {
                    var result = await handler.Handle(new GetEmailPreferencesQuery()).ConfigureAwait(false);
                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Users)
            .Produces<EmailPreferencesDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("GetEmailPreferences");

        app.MapPut("api/users/me/email-preferences",
                async (UpdateEmailPreferencesRequest request, ICommandHandler<UpdateEmailPreferencesCommand> handler) =>
                {
                    var result = await handler.Handle(new UpdateEmailPreferencesCommand { QuizReady = request.QuizReady, News = request.News }).ConfigureAwait(false);
                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.NoContent();
                })
            .WithTags(Tags.Users)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("UpdateEmailPreferences");
    }
}
