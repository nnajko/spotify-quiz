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
                string? sort,
                string? kind,
                IQueryHandler<GetPublicQuizzesQuery, PublicQuizzesResponse> queryHandler) =>
            {
                // Default to Latest. Recognised values: "latest" (default), "top_rated".
                var parsedSort = string.Equals(sort, "top_rated", StringComparison.OrdinalIgnoreCase)
                    ? PublicQuizSort.TopRated
                    : PublicQuizSort.Latest;

                var query = new GetPublicQuizzesQuery(
                    Page: page ?? 1,
                    PageSize: pageSize ?? 12,
                    Search: search,
                    Sort: parsedSort,
                    // "Music" or "Trivia" (case-insensitive); anything else means all kinds.
                    Kind: Enum.TryParse<Domain.Enums.QuizKind>(kind, ignoreCase: true, out var parsedKind) && Enum.IsDefined(parsedKind) && !int.TryParse(kind, out _)
                        ? parsedKind
                        : null);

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

        // "Slumpa ett quiz" on the play page: one random published quiz of the given kind.
        app.MapGet("api/quizzes/public/random", async (
                string? kind,
                IQueryHandler<GetRandomPublicQuizQuery, RandomPublicQuizDto> queryHandler) =>
            {
                var parsedKind = string.Equals(kind, "trivia", StringComparison.OrdinalIgnoreCase)
                    ? Domain.Enums.QuizKind.Trivia
                    : Domain.Enums.QuizKind.Music;

                var result = await queryHandler.Handle(new GetRandomPublicQuizQuery(parsedKind)).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<RandomPublicQuizDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .RequireRateLimiting("public-search")
            .AllowAnonymous()
            .WithName("GetRandomPublicQuiz");

        // "Nästa quiz" after a solo round: up to three published quizzes similar to this one.
        app.MapGet("api/quizzes/{id:guid}/next", async (
                Guid id,
                string? kind,
                IQueryHandler<GetNextQuizzesQuery, NextQuizzesDto> queryHandler) =>
            {
                Domain.Enums.QuizKind? parsedKind = string.Equals(kind, "trivia", StringComparison.OrdinalIgnoreCase)
                    ? Domain.Enums.QuizKind.Trivia
                    : string.Equals(kind, "music", StringComparison.OrdinalIgnoreCase) ? Domain.Enums.QuizKind.Music : null;

                var result = await queryHandler.Handle(new GetNextQuizzesQuery(id, parsedKind)).ConfigureAwait(false);

                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<NextQuizzesDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .RequireRateLimiting("public-search")
            .AllowAnonymous()
            .WithName("GetNextQuizzes");
    }
}