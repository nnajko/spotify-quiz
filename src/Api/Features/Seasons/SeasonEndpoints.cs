using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Queries;
using Application.Features.Seasons.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Seasons;

public sealed class SeasonEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/seasons/{slug}/quizzes", async (
                string slug,
                IQueryHandler<GetSeasonQuizzesQuery, IReadOnlyList<PublicQuizSummaryDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetSeasonQuizzesQuery(slug), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Seasons)
            .Produces<IReadOnlyList<PublicQuizSummaryDto>>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .AllowAnonymous()
            .WithName("GetSeasonQuizzes");
    }
}
