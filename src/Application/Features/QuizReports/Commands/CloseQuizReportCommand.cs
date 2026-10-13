using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.QuizReports.Commands;

/// <summary>
/// Resolves or dismisses a single report. Admins can handle any report; a quiz owner can
/// handle reports on their own quiz.
/// </summary>
public sealed record CloseQuizReportCommand : ICommand
{
    public required Guid ReportId { get; init; }

    /// <summary>
    /// Resolved or Dismissed.
    /// </summary>
    public required QuizReportStatus Status { get; init; }
}

internal sealed class CloseQuizReportCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    TimeProvider timeProvider
) : ICommandHandler<CloseQuizReportCommand>
{
    public async Task<Result> Handle(CloseQuizReportCommand command, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Result.Failure(QuizReportErrors.NotAuthorized);
        }

        if (command.Status is not (QuizReportStatus.Resolved or QuizReportStatus.Dismissed))
        {
            return Result.Failure(QuizReportErrors.InvalidReason);
        }

        var report = await context.QuizReports
            .Include(r => r.Quiz)
            .FirstOrDefaultAsync(r => r.Id == command.ReportId, cancellationToken)
            .ConfigureAwait(false);
        if (report is null)
        {
            return Result.Failure(QuizReportErrors.NotFound);
        }

        if (!currentUser.IsAdmin && report.Quiz?.OwnerId != userId)
        {
            return Result.Failure(QuizReportErrors.NotFound);
        }

        if (report.Status != QuizReportStatus.Open)
        {
            return Result.Failure(QuizReportErrors.AlreadyClosed);
        }

        report.Close(command.Status, userId, timeProvider.GetUtcNow());
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
