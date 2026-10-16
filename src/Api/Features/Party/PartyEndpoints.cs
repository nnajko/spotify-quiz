using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Party;
using Application.Features.Party.Commands;
using Application.Features.Party.Queries;

using Carter;

using Domain.Enums;

using SharedKernel;

namespace Api.Features.Party;

/// <summary>
/// Start a party. With <see cref="PlaylistUrl"/> the songs come from that playlist; without it they
/// are picked at random from the song library, optionally from one <see cref="Decade"/>.
/// </summary>
public sealed class CreatePartyRequest
{
    public string? PlaylistUrl { get; init; }

    /// <summary>Library parties: first year of a decade, e.g. 1980. Null means all songs.</summary>
    public int? Decade { get; init; }

    /// <summary>Library parties: Short (10), Medium (15, default) or Long (25).</summary>
    public QuizLength? Length { get; init; }
}

public sealed class PartyEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Free (no AI, no credit) but needs an account.
        app.MapPost("api/party",
                async (
                    CreatePartyRequest request,
                    ICommandHandler<CreatePartyFromPlaylistCommand, CreatedPartyDto> fromPlaylist,
                    ICommandHandler<CreateLibraryPartyCommand, CreatedPartyDto> fromLibrary
                ) =>
                {
                    var result = string.IsNullOrWhiteSpace(request.PlaylistUrl)
                        ? await fromLibrary.Handle(new CreateLibraryPartyCommand { Decade = request.Decade, Length = request.Length }).ConfigureAwait(false)
                        : await fromPlaylist.Handle(new CreatePartyFromPlaylistCommand { PlaylistUrl = request.PlaylistUrl }).ConfigureAwait(false);
                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Quizzes)
            .Produces<CreatedPartyDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("CreateParty");

        // Which decades a library party can be narrowed to (counts only).
        app.MapGet("api/party/decades",
                async (IQueryHandler<GetPartyDecadesQuery, PartyDecadesDto> handler) =>
                {
                    var result = await handler.Handle(new GetPartyDecadesQuery()).ConfigureAwait(false);
                    return result.IsFailure
                        ? Results.BadRequest(result.ApplicationError)
                        : Results.Ok(result.Value);
                })
            .WithTags(Tags.Quizzes)
            .Produces<PartyDecadesDto>()
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("GetPartyDecades");

        // Solo replay of a party. Same visibility as the quiz itself (parties are private: the
        // owner and admins); other quizzes return Party.NotAParty.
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
