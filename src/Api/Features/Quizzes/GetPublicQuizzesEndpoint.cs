using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class GetPublicQuizzesEndpoint : ICarterModule
{
    public const string ModuleName = "GetPublicQuizzes";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/quizzes/public", async (
                int? page,
                int? pageSize,
                string? search,
                IQueryHandler<GetPublicQuizzesQuery, PublicQuizzesResponse> queryHandler) =>
            {
                var query = new GetPublicQuizzesQuery(
                    Page: page ?? 1,
                    PageSize: pageSize ?? 12,
                    Search: search);

                var result = await queryHandler.Handle(query).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<PublicQuizzesResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .AllowAnonymous()
            .WithName(ModuleName);
    }
}
