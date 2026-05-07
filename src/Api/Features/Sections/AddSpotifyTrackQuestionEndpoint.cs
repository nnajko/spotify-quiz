using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Sections.Commands;

using Carter;

using SharedKernel;

namespace Api.Features.Sections;

public sealed class AddSpotifyTrackQuestionRequest
{
    public required string SpotifyTrackId { get; init; }
}

public sealed class AddSpotifyTrackQuestionEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapPost("api/sections/{sectionId:guid}/questions/spotify", async (
                Guid sectionId,
                AddSpotifyTrackQuestionRequest request,
                ICommandHandler<AddSpotifyTrackQuestionCommand, QuestionDto> handler) =>
            {
                var command = new AddSpotifyTrackQuestionCommand
                {
                    SectionId = sectionId,
                    SpotifyTrackId = request.SpotifyTrackId
                };

                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Sections)
            .Produces<QuestionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("AddSpotifyTrackQuestion");
    }
}
