using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.QuizFavorites.Commands;
using Application.Features.QuizFavorites.Queries;
using Application.Features.Quizzes.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.QuizFavorites;

public sealed class QuizFavoriteEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // GET — public; logged-out users always get { favorited: false, count }.
        app.MapGet("api/quizzes/{id:guid}/favorite", async (
                Guid id,
                IQueryHandler<GetQuizFavoriteQuery, QuizFavoriteDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetQuizFavoriteQuery { QuizId = id }, cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizFavoriteDto>()
            .WithName("GetQuizFavorite");

        app.MapPut("api/quizzes/{id:guid}/favorite", async (
                Guid id,
                ICommandHandler<FavoriteQuizCommand, QuizFavoriteDto> handler) =>
            {
                var result = await handler.Handle(new FavoriteQuizCommand { QuizId = id }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizFavoriteDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("FavoriteQuiz");

        app.MapDelete("api/quizzes/{id:guid}/favorite", async (
                Guid id,
                ICommandHandler<UnfavoriteQuizCommand, QuizFavoriteDto> handler) =>
            {
                var result = await handler.Handle(new UnfavoriteQuizCommand { QuizId = id }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizFavoriteDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("UnfavoriteQuiz");

        // Paginated list of the current user's favorites — used by the /favorites page.
        app.MapGet("api/users/me/favorites", async (
                int? page,
                int? pageSize,
                IQueryHandler<GetMyFavoritesQuery, PublicQuizzesResponse> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(
                        new GetMyFavoritesQuery(page ?? 1, pageSize ?? 12),
                        cancellationToken)
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Users)
            .Produces<PublicQuizzesResponse>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("GetMyFavorites");

        // Just the IDs — used by /explore to colour the bookmark icons on cards.
        app.MapGet("api/users/me/favorite-ids", async (
                IQueryHandler<GetMyFavoriteIdsQuery, IReadOnlyList<Guid>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetMyFavoriteIdsQuery(), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Users)
            .Produces<IReadOnlyList<Guid>>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .RequireAuthorization()
            .WithName("GetMyFavoriteIds");
    }
}
