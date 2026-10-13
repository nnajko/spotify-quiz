using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Quizzes.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Quizzes;

public sealed class GetPublicQuizzesEndpoint : ICarterModule
{
    public const string ModuleName = "GetPublicQuizzes";
    private const int MaxTagFilters = 8;

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/quizzes/public", async (
                int? page,
                int? pageSize,
                string? search,
                string? tagIds,
                string? sort,
                IQueryHandler<GetPublicQuizzesQuery, PublicQuizzesResponse> queryHandler) =>
            {
                // tagIds is a comma-separated list of guids: ?tagIds=abc,def. Parse defensively.
                IReadOnlyList<Guid>? parsedTagIds = null;
                if (!string.IsNullOrWhiteSpace(tagIds))
                {
                    var ids = tagIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(s => Guid.TryParse(s, out var g) ? g : (Guid?)null)
                        .Where(g => g.HasValue)
                        .Select(g => g!.Value)
                        .Distinct()
                        .Take(MaxTagFilters)
                        .ToArray();
                    if (ids.Length > 0)
                    {
                        parsedTagIds = ids;
                    }
                }

                // Default to Latest. Recognised values: "latest" (default), "top_rated".
                var parsedSort = string.Equals(sort, "top_rated", StringComparison.OrdinalIgnoreCase)
                    ? PublicQuizSort.TopRated
                    : PublicQuizSort.Latest;

                var query = new GetPublicQuizzesQuery(
                    Page: page ?? 1,
                    PageSize: pageSize ?? 12,
                    Search: search,
                    TagIds: parsedTagIds,
                    Sort: parsedSort);

                var result = await queryHandler.Handle(query).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<PublicQuizzesResponse>()
            .RequireRateLimiting("public-search")
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .AllowAnonymous()
            .WithName(ModuleName);
    }
}