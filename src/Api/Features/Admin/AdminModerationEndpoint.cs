using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.Moderation;
using Application.Features.Moderation.Commands;
using Application.Features.Moderation.Queries;

using Carter;

using Domain.Enums;

using SharedKernel;

namespace Api.Features.Admin;

/// <summary>
/// Admin endpoints for automated quiz moderation: review results, shadow comparison, and the word list.
/// Approving and rejecting still go through the normal admin quiz endpoints.
/// </summary>
public sealed class AdminModerationEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/moderation")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapGet("overview", async (
                int? days,
                IQueryHandler<GetModerationOverviewQuery, ModerationOverviewDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler
                    .Handle(new GetModerationOverviewQuery { Days = days ?? 30 }, cancellationToken)
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<ModerationOverviewDto>()
            .WithName("AdminGetModerationOverview");

        // Comma-separated quiz ids, e.g. ?quizIds=a,b,c (max 100).
        group.MapGet("reviews/latest", async (
                string? quizIds,
                IQueryHandler<GetLatestModerationReviewsQuery, IReadOnlyList<QuizModerationReviewDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var ids = (quizIds ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(id => Guid.TryParse(id, out var guid) ? guid : (Guid?)null)
                    .ToList();

                if (ids.Any(id => id is null))
                {
                    return Results.BadRequest(new ApplicationError("Moderation.InvalidQuizId", "One or more quiz ids are not valid."));
                }

                var result = await handler
                    .Handle(new GetLatestModerationReviewsQuery { QuizIds = ids.Select(id => id!.Value).ToList() }, cancellationToken)
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<IReadOnlyList<QuizModerationReviewDto>>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminGetLatestModerationReviews");

        group.MapPost("quizzes/{quizId:guid}/review", async (
                Guid quizId,
                ICommandHandler<RequestQuizModerationCommand> handler) =>
            {
                var result = await handler
                    .Handle(new RequestQuizModerationCommand { QuizId = quizId })
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Accepted();
            })
            .Produces(StatusCodes.Status202Accepted)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminRequestQuizModeration");

        group.MapPost("check-text", async (
                CheckModerationTextRequest request,
                ICommandHandler<CheckModerationTextCommand, IReadOnlyList<ModerationWordListHitDto>> handler) =>
            {
                var result = await handler
                    .Handle(new CheckModerationTextCommand { Text = request.Text })
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<IReadOnlyList<ModerationWordListHitDto>>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminCheckModerationText");

        group.MapGet("terms", async (
                IQueryHandler<GetModerationTermsQuery, IReadOnlyList<ModerationTermDto>> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetModerationTermsQuery(), cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<IReadOnlyList<ModerationTermDto>>()
            .WithName("AdminGetModerationTerms");

        group.MapPost("terms", async (
                CreateModerationTermRequest request,
                ICommandHandler<CreateModerationTermCommand, ModerationTermDto> handler) =>
            {
                if (!Enum.TryParse<ModerationTermKind>(request.Kind, ignoreCase: true, out var kind)
                    || !Enum.IsDefined(kind))
                {
                    return Results.BadRequest(new ApplicationError("Moderation.InvalidKind", "Kind must be Deny or Allow."));
                }

                var result = await handler
                    .Handle(new CreateModerationTermCommand { Term = request.Term, Kind = kind, Note = request.Note })
                    .ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<ModerationTermDto>()
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminCreateModerationTerm");

        group.MapDelete("terms/{id:guid}", async (
                Guid id,
                ICommandHandler<DeleteModerationTermCommand> handler) =>
            {
                var result = await handler.Handle(new DeleteModerationTermCommand { Id = id }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.NoContent();
            })
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .WithName("AdminDeleteModerationTerm");
    }
}

public sealed record CheckModerationTextRequest
{
    public required string Text { get; init; }
}

public sealed record CreateModerationTermRequest
{
    public required string Term { get; init; }

    /// <summary>"Deny" or "Allow".</summary>
    public required string Kind { get; init; }

    public string? Note { get; init; }
}
