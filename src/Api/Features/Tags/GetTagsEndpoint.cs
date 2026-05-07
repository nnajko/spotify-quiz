using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Tags.Queries;

using Carter;

// Namespace deliberately differs from the folder name (Tags) to avoid colliding with
// Api.Common.Constants.Tags, which is referenced as `Tags` from many endpoints.
namespace Api.Features.TagFeature;

public sealed class GetTagsEndpoint : ICarterModule
{
    public const string ModuleName = "GetTags";

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("api/tags", async (
                IQueryHandler<GetTagsQuery, IReadOnlyList<TagDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetTagsQuery(), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.TagsGroup)
            .Produces<IReadOnlyList<TagDto>>()
            .WithName(ModuleName);
    }
}
