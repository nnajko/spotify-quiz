using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Banners.Commands;
using Application.Features.Banners.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class AdminBannersEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/banners")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapGet("", async (
                IQueryHandler<GetBannersQuery, IReadOnlyList<BannerDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetBannersQuery(), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<IReadOnlyList<BannerDto>>()
            .WithName("AdminGetBanners");

        group.MapPost("", async (
                CreateBannerRequest request,
                ICommandHandler<CreateBannerCommand, BannerDto> handler) =>
            {
                var command = new CreateBannerCommand
                {
                    Text = request.Text,
                    Activate = request.Activate,
                    LinkUrl = request.LinkUrl,
                    LinkLabel = request.LinkLabel
                };
                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<BannerDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminCreateBanner");

        group.MapPut("{id:guid}", async (
                Guid id,
                UpdateBannerRequest request,
                ICommandHandler<UpdateBannerCommand, BannerDto> handler) =>
            {
                var command = new UpdateBannerCommand
                {
                    Id = id,
                    Text = request.Text,
                    LinkUrl = request.LinkUrl,
                    LinkLabel = request.LinkLabel
                };
                var result = await handler.Handle(command).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<BannerDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminUpdateBanner");

        group.MapDelete("{id:guid}", async (
                Guid id,
                ICommandHandler<DeleteBannerCommand> handler) =>
            {
                var result = await handler.Handle(new DeleteBannerCommand { Id = id }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminDeleteBanner");

        // POST /api/admin/banners/activate with { id: Guid? } body. Pass null to deactivate all.
        group.MapPost("activate", async (
                ActivateBannerRequest request,
                ICommandHandler<ActivateBannerCommand, BannerDto?> handler) =>
            {
                var result = await handler.Handle(new ActivateBannerCommand { Id = request.Id }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<BannerDto?>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminActivateBanner");
    }
}

public sealed record CreateBannerRequest
{
    public required string Text { get; init; }
    public bool Activate { get; init; }
    public string? LinkUrl { get; init; }
    public string? LinkLabel { get; init; }
}

public sealed record UpdateBannerRequest
{
    public required string Text { get; init; }
    public string? LinkUrl { get; init; }
    public string? LinkLabel { get; init; }
}

public sealed record ActivateBannerRequest
{
    public Guid? Id { get; init; }
}
