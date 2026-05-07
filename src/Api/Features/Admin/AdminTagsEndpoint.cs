using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Tags.Commands;
using Application.Features.Tags.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminTagsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/tags")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapGet("", async (
                IQueryHandler<GetTagsQuery, IReadOnlyList<TagDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetTagsQuery { IncludeInactive = true }, cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<IReadOnlyList<TagDto>>()
            .WithName("AdminGetTags");

        group.MapPost("", async (
                CreateTagRequest request,
                ICommandHandler<CreateTagCommand, TagDto> handler) =>
            {
                var command = new CreateTagCommand
                {
                    Slug = request.Slug,
                    Name = request.Name,
                    IsActive = request.IsActive
                };
                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<TagDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminCreateTag");

        group.MapPut("{id:guid}", async (
                Guid id,
                UpdateTagRequest request,
                ICommandHandler<UpdateTagCommand, TagDto> handler) =>
            {
                var command = new UpdateTagCommand
                {
                    Id = id,
                    Slug = request.Slug,
                    Name = request.Name,
                    IsActive = request.IsActive
                };
                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<TagDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminUpdateTag");

        group.MapDelete("{id:guid}", async (
                Guid id,
                ICommandHandler<DeleteTagCommand> handler) =>
            {
                var result = await handler.Handle(new DeleteTagCommand { Id = id }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminDeleteTag");
    }
}

public sealed record CreateTagRequest
{
    public required string Slug { get; init; }
    public required string Name { get; init; }
    public bool IsActive { get; init; } = true;
}

public sealed record UpdateTagRequest
{
    public required string Slug { get; init; }
    public required string Name { get; init; }
    public required bool IsActive { get; init; }
}
