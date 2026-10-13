using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Reengagement.Queries;

public sealed record GetReengagementStatusQuery : IQuery<ReengagementStatusDto>;

internal sealed class GetReengagementStatusQueryHandler(
    IApplicationDbContext context,
    IReengagementSettings settings
) : IQueryHandler<GetReengagementStatusQuery, ReengagementStatusDto>
{
    internal const int MaxRecipientsListed = 500;

    public async Task<Result<ReengagementStatusDto>> Handle(GetReengagementStatusQuery query, CancellationToken cancellationToken = default)
    {
        var counts = await context.ReengagementRecipients
            .AsNoTracking()
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int CountOf(ReengagementStatus status) => counts.FirstOrDefault(c => c.Status == status)?.Count ?? 0;

        var bonusGranted = await context.ReengagementRecipients
            .CountAsync(r => r.BonusCreditGrantedOnUtc != null, cancellationToken)
            .ConfigureAwait(false);

        var lastAttempt = await context.ReengagementRecipients
            .MaxAsync(r => r.LastAttemptOnUtc, cancellationToken)
            .ConfigureAwait(false);

        var queued = CountOf(ReengagementStatus.Queued);
        DateTimeOffset? nextBatch = queued == 0
            ? null
            : lastAttempt?.AddMinutes(settings.BatchIntervalMinutes) ?? DateTimeOffset.UtcNow;

        var recipients = await context.ReengagementRecipients
            .AsNoTracking()
            .OrderByDescending(r => r.QueuedOnUtc)
            .ThenBy(r => r.Id)
            .Take(MaxRecipientsListed)
            .Select(r => new ReengagementRecipientDto
            {
                UserId = r.UserId,
                Email = r.User != null ? r.User.Email : string.Empty,
                Status = r.Status.ToString(),
                Attempts = r.Attempts,
                LastError = r.LastError,
                QueuedOnUtc = r.QueuedOnUtc,
                SentOnUtc = r.SentOnUtc,
                BonusCreditGranted = r.BonusCreditGrantedOnUtc != null
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new ReengagementStatusDto
        {
            Queued = queued,
            Sent = CountOf(ReengagementStatus.Sent),
            Failed = CountOf(ReengagementStatus.Failed),
            Skipped = CountOf(ReengagementStatus.Skipped),
            BonusCreditsGranted = bonusGranted,
            NextBatchNotBeforeUtc = nextBatch,
            BatchSize = settings.BatchSize,
            BatchIntervalMinutes = settings.BatchIntervalMinutes,
            Recipients = recipients
        };
    }
}
