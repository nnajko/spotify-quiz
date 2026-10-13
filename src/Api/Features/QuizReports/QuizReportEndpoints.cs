using Api.Common.Constants;
using Api.Common.Extensions;

using Application.Abstractions.Messaging;
using Application.Features.QuizReports;
using Application.Features.QuizReports.Commands;
using Application.Features.QuizReports.Queries;

using Domain.Enums;

using Carter;

using SharedKernel;
using SharedKernel.Errors;

namespace Api.Features.QuizReports;

public sealed class CreateQuizReportRequest
{
    public Guid? QuestionId { get; init; }
    public required string Reason { get; init; }
    public string? Comment { get; init; }
}

public sealed class ResolveQuizReportsRequest
{
    public Guid? QuestionId { get; init; }
}

/// <summary>
/// Player reports about wrong or inappropriate quizzes and questions, plus the owner's view
/// of the open reports on their quiz.
/// </summary>
public sealed class QuizReportEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Anonymous allowed: anyone who can see the quiz can report it.
        app.MapPost("api/quizzes/{id:guid}/reports", async (
                Guid id,
                CreateQuizReportRequest request,
                HttpContext httpContext,
                ICommandHandler<CreateQuizReportCommand> handler) =>
            {
                if (!Enum.TryParse<QuizReportReason>(request.Reason, ignoreCase: true, out var reason)
                    || !Enum.IsDefined(reason))
                {
                    return Results.BadRequest(QuizReportErrors.InvalidReason);
                }

                var result = await handler.Handle(new CreateQuizReportCommand
                {
                    QuizId = id,
                    QuestionId = request.QuestionId,
                    Reason = reason,
                    Comment = request.Comment,
                    ClientIp = httpContext.GetClientIp()
                }).ConfigureAwait(false);

                if (result.IsSuccess)
                {
                    return Results.NoContent();
                }

                return result.ApplicationError.Code switch
                {
                    var code when code == QuizErrors.NotFound.Code => Results.NotFound(result.ApplicationError),
                    var code when code == QuizReportErrors.RateLimited.Code => Results.Json(
                        result.ApplicationError, statusCode: StatusCodes.Status429TooManyRequests),
                    _ => Results.BadRequest(result.ApplicationError)
                };
            })
            .WithTags(Tags.Quizzes)
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ApplicationError>(StatusCodes.Status400BadRequest)
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous()
            .RequireRateLimiting("anonymous-public")
            .WithName("CreateQuizReport");

        app.MapGet("api/quizzes/{id:guid}/reports", async (
                Guid id,
                IQueryHandler<GetQuizReportsQuery, QuizReportSummaryDto> handler,
                CancellationToken cancellationToken) =>
            {
                var result = await handler.Handle(new GetQuizReportsQuery { QuizId = id }, cancellationToken).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<QuizReportSummaryDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .RequireAuthorization()
            .WithName("GetQuizReports");

        // Owner marks the reports on a question (or the quiz itself) as fixed.
        app.MapPost("api/quizzes/{id:guid}/reports/resolve", async (
                Guid id,
                ResolveQuizReportsRequest request,
                ICommandHandler<ResolveQuizReportsCommand, ResolvedReportsDto> handler) =>
            {
                var result = await handler.Handle(new ResolveQuizReportsCommand
                {
                    QuizId = id,
                    QuestionId = request.QuestionId
                }).ConfigureAwait(false);
                return result.IsFailure
                    ? Results.NotFound(result.ApplicationError)
                    : Results.Ok(result.Value);
            })
            .WithTags(Tags.Quizzes)
            .Produces<ResolvedReportsDto>()
            .Produces<ApplicationError>(StatusCodes.Status404NotFound)
            .RequireAuthorization()
            .WithName("ResolveQuizReports");
    }
}
