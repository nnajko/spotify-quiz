using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizReports.Queries;

/// <summary>
/// Open reports on a quiz, grouped per question, for the quiz owner (or an admin).
/// Reporter identities are never exposed.
/// </summary>
public sealed record GetQuizReportsQuery : IQuery<QuizReportSummaryDto>
{
    public required Guid QuizId { get; init; }
}

internal sealed class GetQuizReportsQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetQuizReportsQuery, QuizReportSummaryDto>
{
    public async Task<Result<QuizReportSummaryDto>> Handle(GetQuizReportsQuery query, CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == query.QuizId)
            .Select(q => new { q.OwnerId })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null
            || currentUser.UserId is not { } userId
            || (!currentUser.IsAdmin && quiz.OwnerId != userId))
        {
            return Result.Failure<QuizReportSummaryDto>(QuizErrors.NotFound);
        }

        var reports = await context.QuizReports
            .AsNoTracking()
            .Where(r => r.QuizId == query.QuizId && r.Status == QuizReportStatus.Open)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new { QuestionId = r.QuestionId ?? r.TriviaQuestionId, r.Reason, r.Comment, r.CreatedAt })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var groups = reports
            .GroupBy(r => r.QuestionId)
            .Select(g => new QuestionReportGroupDto
            {
                QuestionId = g.Key,
                Count = g.Count(),
                Reasons = g.GroupBy(r => r.Reason).ToDictionary(r => r.Key.ToString(), r => r.Count()),
                Comments = g.Where(r => r.Comment != null)
                    .Select(r => new ReportCommentDto { Reason = r.Reason.ToString(), Comment = r.Comment!, CreatedAt = r.CreatedAt })
                    .ToList()
            })
            .OrderByDescending(g => g.Count)
            .ToList();

        return new QuizReportSummaryDto
        {
            QuizId = query.QuizId,
            OpenCount = reports.Count,
            Groups = groups
        };
    }
}
