using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Collections;
using Application.Features.Collections.Commands;
using Application.Features.Collections.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class UpdateTagCollectionRequest
{
    public required bool IsCollection { get; init; }
    public string? TitleSv { get; init; }
    public string? TitleEn { get; init; }
    public string? IntroSv { get; init; }
    public string? IntroEn { get; init; }
    public int SortOrder { get; init; }
}

public sealed class AdminCollectionsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/collections")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapGet("", async (
                IQueryHandler<GetAdminCollectionsQuery, IReadOnlyList<AdminCollectionDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetAdminCollectionsQuery(), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<IReadOnlyList<AdminCollectionDto>>()
            .WithName("AdminGetCollections");

        group.MapPut("{tagId:guid}", async (
                Guid tagId,
                UpdateTagCollectionRequest request,
                ICommandHandler<UpdateTagCollectionCommand, AdminCollectionDto> handler) =>
            {
                var command = new UpdateTagCollectionCommand
                {
                    TagId = tagId,
                    IsCollection = request.IsCollection,
                    TitleSv = request.TitleSv,
                    TitleEn = request.TitleEn,
                    IntroSv = request.IntroSv,
                    IntroEn = request.IntroEn,
                    SortOrder = request.SortOrder
                };
                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<AdminCollectionDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminUpdateCollection");
    }
}
