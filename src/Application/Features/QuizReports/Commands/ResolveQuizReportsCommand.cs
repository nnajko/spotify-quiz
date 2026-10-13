using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizReports.Commands;

/// <summary>
/// Marks all open reports on one question (or on the quiz itself when QuestionId is null)
/// as resolved, typically after the owner fixed or regenerated the question.
/// </summary>
public sealed record ResolveQuizReportsCommand : ICommand<ResolvedReportsDto>
{
    public required Guid QuizId { get; init; }
    public Guid? QuestionId { get; init; }
}

internal sealed class ResolveQuizReportsCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    TimeProvider timeProvider
) : ICommandHandler<ResolveQuizReportsCommand, ResolvedReportsDto>
{
    public async Task<Result<ResolvedReportsDto>> Handle(ResolveQuizReportsCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure<ResolvedReportsDto>(QuizReportErrors.NotAuthorized);
        }

        var ownerId = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == command.QuizId)
            .Select(q => new { q.OwnerId })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (ownerId is null || (!currentUser.IsAdmin && ownerId.OwnerId != userId))
        {
            return Result.Failure<ResolvedReportsDto>(QuizErrors.NotFound);
        }

        var reports = await context.QuizReports
            .Where(r => r.QuizId == command.QuizId
                        && r.QuestionId == command.QuestionId
                        && r.Status == QuizReportStatus.Open)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var now = timeProvider.GetUtcNow();
        foreach (var report in reports)
        {
            report.Close(QuizReportStatus.Resolved, userId, now);
        }

        if (reports.Count > 0)
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return new ResolvedReportsDto { Resolved = reports.Count };
    }
}
