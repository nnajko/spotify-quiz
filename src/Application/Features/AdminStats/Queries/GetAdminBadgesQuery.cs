using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.AdminStats.Queries;

public sealed record AdminBadgesDto
{
    public required int PendingReview { get; init; }
    public required int OpenReports { get; init; }
    public required int UnreadMessages { get; init; }

    /// <summary>
    /// Quizzes waiting for review whose latest automated moderation didn't approve them
    /// (it asked for changes or left the decision to a human).
    /// </summary>
    public required int ModerationFlagged { get; init; }
}

/// <summary>Cheap counts for the admin sidebar badges.</summary>
public sealed record GetAdminBadgesQuery : IQuery<AdminBadgesDto>;

internal sealed class GetAdminBadgesQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetAdminBadgesQuery, AdminBadgesDto>
{
    public async Task<Result<AdminBadgesDto>> Handle(GetAdminBadgesQuery query, CancellationToken cancellationToken = default)
    {
        var pendingReview = await context.Quizzes
            .CountAsync(q => q.PublicationStatus == PublicationStatus.PendingApproval, cancellationToken)
            .ConfigureAwait(false);

        var openReports = await context.QuizReports
            .CountAsync(r => r.Status == QuizReportStatus.Open, cancellationToken)
            .ConfigureAwait(false);

        var unreadMessages = await context.ContactMessages
            .CountAsync(m => !m.IsRead, cancellationToken)
            .ConfigureAwait(false);

        var moderationFlagged = await context.Quizzes
            .Where(q => q.PublicationStatus == PublicationStatus.PendingApproval)
            .Select(q => context.QuizModerationReviews
                .Where(r => r.QuizId == q.Id)
                .OrderByDescending(r => r.Created)
                .Select(r => (ModerationDecision?)r.FinalDecision)
                .FirstOrDefault())
            .CountAsync(d => d != null && d != ModerationDecision.Approve, cancellationToken)
            .ConfigureAwait(false);

        return new AdminBadgesDto
        {
            PendingReview = pendingReview,
            OpenReports = openReports,
            UnreadMessages = unreadMessages,
            ModerationFlagged = moderationFlagged
        };
    }
}
