using Api.Common.Constants;

using Application.Abstractions.Messaging;
using Application.Features.QuizReports;
using Application.Features.QuizReports.Commands;
using Application.Features.QuizReports.Queries;

using Domain.Enums;

using Carter;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.Admin;

/// <summary>
/// Admin handling of player reports on quizzes and questions.
/// </summary>
public sealed class AdminQuizReportsEndpoint : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("api/admin/reports")
            .WithTags(Tags.Admin)
            .RequireAuthorization("Admin");

        group.MapGet("", async (
                string? status,
                string? reason,
                string? search,
                int? page,
                int? pageSize,
                IQueryHandler<GetAdminQuizReportsQuery, AdminQuizReportsResponse> handler,
                CancellationToken cancellationToken) =>
            {
                QuizReportStatus? statusFilter = null;
                if (!string.IsNullOrEmpty(status))
                {
                    if (!Enum.TryParse<QuizReportStatus>(status, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                    {
                        return Results.BadRequest(QuizReportErrors.InvalidReason);
                    }

                    statusFilter = parsed;
                }

                QuizReportReason? reasonFilter = null;
                if (!string.IsNullOrEmpty(reason))
                {
                    if (!Enum.TryParse<QuizReportReason>(reason, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                    {
                        return Results.BadRequest(QuizReportErrors.InvalidReason);
                    }

                    reasonFilter = parsed;
                }

                var result = await handler.Handle(new GetAdminQuizReportsQuery
                {
                    Status = statusFilter,
                    Reason = reasonFilter,
                    Search = search,
                    Page = page ?? 1,
                    PageSize = pageSize ?? 20
                }, cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.BadRequest(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .Produces<AdminQuizReportsResponse>()
            .WithName("AdminGetQuizReports");

        group.MapGet("open-count", async (
                IQueryHandler<GetOpenQuizReportCountQuery, OpenReportCountDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetOpenQuizReportCountQuery(), cancellationToken).ConfigureAwait(false);
                return Results.Ok(result.Value);
            })
            .Produces<OpenReportCountDto>()
            .WithName("AdminGetOpenQuizReportCount");

        group.MapPost("{id:guid}/resolve", (Guid id, ICommandHandler<CloseQuizReportCommand> handler) =>
                CloseAsync(id, QuizReportStatus.Resolved, handler))
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminResolveQuizReport");

        group.MapPost("{id:guid}/dismiss", (Guid id, ICommandHandler<CloseQuizReportCommand> handler) =>
                CloseAsync(id, QuizReportStatus.Dismissed, handler))
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .WithName("AdminDismissQuizReport");
    }

    private static async Task<IResult> CloseAsync(Guid id, QuizReportStatus status, ICommandHandler<CloseQuizReportCommand> handler)
    {
        var result = await handler.Handle(new CloseQuizReportCommand { ReportId = id, Status = status }).ConfigureAwait(false);
        if (result.IsSuccess)
        {
            return Results.NoContent();
        }

        return result.ApplicationError.Code == QuizReportErrors.NotFound.Code
            ? Results.NotFound(result.ApplicationError)
            : Results.BadRequest(result.ApplicationError);
    }
}
