using System.Diagnostics.CodeAnalysis;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.QuizReports.Queries;

/// <summary>
/// Paged list of reports for the admin panel, newest first.
/// </summary>
public sealed record GetAdminQuizReportsQuery : IQuery<AdminQuizReportsResponse>
{
    public QuizReportStatus? Status { get; init; }
    public QuizReportReason? Reason { get; init; }

    /// <summary>Matches the quiz title or the reporter's comment.</summary>
    public string? Search { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

internal sealed class GetAdminQuizReportsQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetAdminQuizReportsQuery, AdminQuizReportsResponse>
{
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Search terms are lower-cased to match the SQL lower() comparison")]
    public async Task<Result<AdminQuizReportsResponse>> Handle(GetAdminQuizReportsQuery query, CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var reports = context.QuizReports.AsNoTracking();
        if (query.Status is { } status)
        {
            reports = reports.Where(r => r.Status == status);
        }

        if (query.Reason is { } reason)
        {
            reports = reports.Where(r => r.Reason == reason);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim().ToLowerInvariant()}%";
                // ToLower(), not ToLowerInvariant(): Npgsql can't translate the invariant variant
#pragma warning disable CA1304, CA1311 // EF translates ToLower() to SQL lower()
            reports = reports.Where(r =>
                (r.Quiz != null && EF.Functions.Like(r.Quiz.Title.ToLower(), pattern)) ||
                (r.Comment != null && EF.Functions.Like(r.Comment.ToLower(), pattern)));
#pragma warning restore CA1304, CA1311
        }

        var totalCount = await reports.CountAsync(cancellationToken).ConfigureAwait(false);

        var rows = await reports
            .OrderByDescending(r => r.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new
            {
                r.Id,
                r.QuizId,
                QuizTitle = r.Quiz!.Title,
                r.Quiz.PublicationStatus,
                QuestionId = r.QuestionId ?? r.TriviaQuestionId,
                QuestionText = r.Question != null ? r.Question.SongQuestion : r.TriviaQuestion != null ? r.TriviaQuestion.Text : null,
                QuestionAnswer = r.Question != null ? r.Question.SongAnswer : r.TriviaQuestion != null ? r.TriviaQuestion.CorrectAnswer : null,
                SongTitle = r.Question != null
                    ? context.Songs.Where(s => s.Id == r.Question.SongId).Select(s => s.Title).FirstOrDefault()
                    : null,
                SongArtist = r.Question != null
                    ? context.Songs.Where(s => s.Id == r.Question.SongId).Select(s => s.Artist).FirstOrDefault()
                    : null,
                r.Reason,
                r.Comment,
                r.Status,
                LoggedIn = r.ReporterUserId != null,
                r.CreatedAt,
                r.ResolvedAt
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var items = rows.Select(r => new AdminQuizReportDto
        {
            Id = r.Id,
            QuizId = r.QuizId,
            QuizTitle = r.QuizTitle,
            QuizPublicationStatus = r.PublicationStatus.ToString(),
            QuestionId = r.QuestionId,
            QuestionText = r.QuestionText,
            QuestionAnswer = r.QuestionAnswer,
            SongTitle = r.SongTitle,
            SongArtist = r.SongArtist,
            Reason = r.Reason.ToString(),
            Comment = r.Comment,
            Status = r.Status.ToString(),
            ReportedByLoggedInUser = r.LoggedIn,
            CreatedAt = r.CreatedAt,
            ResolvedAt = r.ResolvedAt
        }).ToList();

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return new AdminQuizReportsResponse
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            HasNextPage = page < totalPages,
            HasPreviousPage = page > 1
        };
    }
}
