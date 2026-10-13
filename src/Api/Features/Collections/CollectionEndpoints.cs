using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Collections;
using Application.Features.Collections.Queries;
using Application.Features.Quizzes.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Collections;

public sealed class CollectionPageResponse
{
    public required CollectionDto Collection { get; init; }
    public required PublicQuizzesResponse Quizzes { get; init; }
}

/// <summary>
/// Public themed collections. These are fetched server-side by the frontend for SSR, so (like
/// the public quiz listing) they rely on caching instead of a per-IP rate limit: every visitor
/// would otherwise share the frontend server's IP bucket.
/// </summary>
public sealed class CollectionEndpoints : ICarterModule
{
    private const int MaxPageSize = 24;

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/collections", async (
                IQueryHandler<GetCollectionsQuery, IReadOnlyList<CollectionDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetCollectionsQuery(), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.TagsGroup)
            .Produces<IReadOnlyList<CollectionDto>>()
            .AllowAnonymous()
            .WithName("GetCollections");

        app.MapGet("api/collections/{slug}", async (
                string slug,
                IQueryHandler<GetCollectionBySlugQuery, CollectionDto> collectionHandler,
                IQueryHandler<GetPublicQuizzesQuery, PublicQuizzesResponse> quizzesHandler,
                CancellationToken cancellationToken,
                int page = 1,
                int pageSize = 12) =>
            {
                var collection = await collectionHandler
                    .Handle(new GetCollectionBySlugQuery(slug), cancellationToken)
                    .ConfigureAwait(false);
                if (collection.IsFailure)
                {
                    return Results.NotFound(collection.ApplicationError);
                }

                // Unsearched listings filtered by a single tag are cached by GetPublicQuizzesQuery.
                var quizzes = await quizzesHandler
                    .Handle(
                        new GetPublicQuizzesQuery(
                            Page: Math.Clamp(page, 1, 1000),
                            PageSize: Math.Clamp(pageSize, 1, MaxPageSize),
                            TagIds: [collection.Value.TagId]),
                        cancellationToken)
                    .ConfigureAwait(false);
                if (quizzes.IsFailure)
                {
                    return Results.BadRequest(quizzes.ApplicationError);
                }

                return Results.Ok(new CollectionPageResponse
                {
                    Collection = collection.Value,
                    Quizzes = quizzes.Value
                });
            })
            .WithTags(Tags.TagsGroup)
            .Produces<CollectionPageResponse>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .AllowAnonymous()
            .WithName("GetCollection");
    }
}
