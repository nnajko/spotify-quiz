using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Features.Reengagement.Commands;
using Application.Features.Reengagement.Queries;

using Carter;

using SharedKernel;

namespace Api.Features.Admin;

public sealed class QueueReengagementRequest
{
    public required DateTimeOffset Since { get; init; }
}

public sealed class SendReengagementTestEmailRequest
{
    public string? Language { get; init; }
}

/// <summary>
/// Admin tooling for re-contacting users whose verification email never arrived.
/// </summary>
public sealed class AdminReengagementEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/reengagement")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapGet("preview", async (
                DateTimeOffset? since,
                IQueryHandler<GetReengagementPreviewQuery, ReengagementPreviewDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler
                    .Handle(new GetReengagementPreviewQuery { Since = since }, cancellationToken)
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<ReengagementPreviewDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminGetReengagementPreview");

        group.MapPost("queue", async (
                QueueReengagementRequest request,
                ICommandHandler<QueueReengagementCommand, QueueReengagementResultDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler
                    .Handle(new QueueReengagementCommand { Since = request.Since }, cancellationToken)
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<QueueReengagementResultDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminQueueReengagement");

        group.MapGet("status", async (
                IQueryHandler<GetReengagementStatusQuery, ReengagementStatusDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler
                    .Handle(new GetReengagementStatusQuery(), cancellationToken)
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<ReengagementStatusDto>()
            .WithName("AdminGetReengagementStatus");

        group.MapPost("test-email", async (
                SendReengagementTestEmailRequest request,
                ICommandHandler<SendReengagementTestEmailCommand, ReengagementTestEmailResultDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler
                    .Handle(new SendReengagementTestEmailCommand { Language = request.Language }, cancellationToken)
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<ReengagementTestEmailResultDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminSendReengagementTestEmail");
    }
}
