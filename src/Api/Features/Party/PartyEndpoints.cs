using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Party;
using Application.Features.Party.Commands;
using Application.Features.Party.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Party;

public sealed class CreatePartyRequest
{
    public required string PlaylistUrl { get; init; }
}

public sealed class PartyEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Free (no AI, no credit) but needs an account.
        app.MapPost("api/party",
                async (CreatePartyRequest request, ICommandHandler<CreatePartyFromPlaylistCommand, CreatedPartyDto> handler) =>
                {
                    var result = await handler.Handle(new CreatePartyFromPlaylistCommand { PlaylistUrl = request.PlaylistUrl }).ConfigureAwait(false);
                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Quizzes)
            .Produces<CreatedPartyDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("CreatePartyFromPlaylist");

        // Solo party play. Same visibility as the quiz itself: anyone for published quizzes,
        // owners and admins for the rest.
        app.MapGet("api/quizzes/{id:guid}/party",
                async (Guid id, IQueryHandler<GetPartyRoundQuery, PartyRoundDto> handler) =>
                {
                    var result = await handler.Handle(new GetPartyRoundQuery { QuizId = id }).ConfigureAwait(false);
                    if (result.IsSuccess)
                    {
                        return Results.Ok(result.Value);
                    }

                    return result.ApplicationError.Code == SharedKernel.Errors.QuizErrors.NotFound.Code
                        ? Results.NotFound(result.ApplicationError)
                        : Results.BadRequest(result.ApplicationError);
                })
            .WithTags(Tags.Quizzes)
            .Produces<PartyRoundDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("GetPartyRound");
    }
}
