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
                string? tagIds,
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
                        .ToArray();
                    if (ids.Length > 0)
                    {
                        parsedTagIds = ids;
                    }
                }

                var query = new GetPublicQuizzesQuery(
                    Page: page ?? 1,
                    PageSize: pageSize ?? 12,
                    Search: search,
                    TagIds: parsedTagIds);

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