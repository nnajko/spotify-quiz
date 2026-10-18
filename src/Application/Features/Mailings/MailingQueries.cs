using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Mailings;

public sealed record GetMailingsQuery : IQuery<IReadOnlyList<MailingSummaryDto>>;

public sealed record GetMailingQuery(Guid Id) : IQuery<MailingDetailDto>;

/// <summary>Renders unsaved content as the signed-in admin would receive it.</summary>
public sealed record PreviewMailingQuery(string Subject, string Preheader, string Body) : IQuery<MailingPreviewDto>;

public sealed record CountMailingAudienceQuery(MailingAudience Audience) : IQuery<MailingAudienceCountDto>;

internal static class MailingCounts
{
    internal sealed record Row(Guid MailingId, MailingRecipientStatus Status, int Count, int Bonus);

    public static async Task<Dictionary<Guid, MailingCountsDto>> ForAsync(
        IApplicationDbContext context, IReadOnlyCollection<Guid> mailingIds, CancellationToken cancellationToken)
    {
        var rows = await context.MailingRecipients
            .AsNoTracking()
            .Where(r => mailingIds.Contains(r.MailingId))
            .GroupBy(r => new { r.MailingId, r.Status })
            .Select(g => new Row(g.Key.MailingId, g.Key.Status, g.Count(), g.Count(r => r.BonusGrantedOnUtc != null)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return mailingIds.ToDictionary(id => id, id =>
        {
            var mine = rows.Where(r => r.MailingId == id).ToList();
            int Of(MailingRecipientStatus status) => mine.Where(r => r.Status == status).Sum(r => r.Count);
            return new MailingCountsDto
            {
                Total = mine.Sum(r => r.Count),
                Pending = Of(MailingRecipientStatus.Pending),
                Sent = Of(MailingRecipientStatus.Sent),
                Failed = Of(MailingRecipientStatus.Failed),
                Skipped = Of(MailingRecipientStatus.Skipped),
                BonusGranted = mine.Sum(r => r.Bonus)
            };
        });
    }

    public static Task<int> SentLast24HoursAsync(IApplicationDbContext context, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var since = now.AddHours(-24);
        return context.MailingRecipients.CountAsync(r => r.SentOnUtc != null && r.SentOnUtc > since, cancellationToken);
    }

    public static MailingSummaryDto Summary(Mailing m, MailingCountsDto counts) => new()
    {
        Id = m.Id,
        Name = m.Name,
        Subject = m.Subject,
        Status = m.Status.ToString(),
        Audience = m.Audience.ToString(),
        GrantBonusCredit = m.GrantBonusCredit,
        CreatedOnUtc = m.CreatedOnUtc,
        UpdatedOnUtc = m.UpdatedOnUtc,
        StartedOnUtc = m.StartedOnUtc,
        CompletedOnUtc = m.CompletedOnUtc,
        CancelledOnUtc = m.CancelledOnUtc,
        Counts = counts
    };
}

internal sealed class GetMailingsQueryHandler(IApplicationDbContext context, ICurrentUser currentUser)
    : IQueryHandler<GetMailingsQuery, IReadOnlyList<MailingSummaryDto>>
{
    public async Task<Result<IReadOnlyList<MailingSummaryDto>>> Handle(GetMailingsQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<IReadOnlyList<MailingSummaryDto>>(UserErrors.NotAuthorized);
        }

        var mailings = await context.Mailings
            .AsNoTracking()
            .OrderByDescending(m => m.CreatedOnUtc)
            .Take(200)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var counts = await MailingCounts.ForAsync(context, mailings.Select(m => m.Id).ToList(), cancellationToken).ConfigureAwait(false);
        return mailings.Select(m => MailingCounts.Summary(m, counts[m.Id])).ToList();
    }
}

internal sealed class GetMailingQueryHandler(IApplicationDbContext context, ICurrentUser currentUser, IMailingSettings settings)
    : IQueryHandler<GetMailingQuery, MailingDetailDto>
{
    internal const int MaxFailuresListed = 200;

    public async Task<Result<MailingDetailDto>> Handle(GetMailingQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin)
        {
            return Result.Failure<MailingDetailDto>(UserErrors.NotAuthorized);
        }

        var mailing = await context.Mailings.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == query.Id, cancellationToken)
            .ConfigureAwait(false);
        if (mailing is null)
        {
            return Result.Failure<MailingDetailDto>(MailingErrors.NotFound);
        }

        var counts = await MailingCounts.ForAsync(context, [mailing.Id], cancellationToken).ConfigureAwait(false);
        var failures = await context.MailingRecipients.AsNoTracking()
            .Where(r => r.MailingId == mailing.Id && r.Status == MailingRecipientStatus.Failed)
            .OrderBy(r => r.Email)
            .Take(MaxFailuresListed)
            .Select(r => new MailingFailureDto { RecipientId = r.Id, Email = r.Email, Error = r.Error, Attempts = r.Attempts })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var startedBy = mailing.StartedByUserId is { } startedById
            ? await context.Users.AsNoTracking().Where(u => u.Id == startedById).Select(u => u.Email)
                .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false)
            : null;

        return new MailingDetailDto
        {
            Summary = MailingCounts.Summary(mailing, counts[mailing.Id]),
            Preheader = mailing.Preheader,
            Body = mailing.Body,
            StartedByEmail = startedBy,
            Failures = failures,
            PerMinute = settings.PerMinute,
            DailyLimit = settings.DailyLimit,
            SentLast24Hours = await MailingCounts.SentLast24HoursAsync(context, DateTimeOffset.UtcNow, cancellationToken).ConfigureAwait(false)
        };
    }
}

internal sealed class PreviewMailingQueryHandler(IApplicationDbContext context, ICurrentUser currentUser, MailingComposer composer)
    : IQueryHandler<PreviewMailingQuery, MailingPreviewDto>
{
    public async Task<Result<MailingPreviewDto>> Handle(PreviewMailingQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin || currentUser.UserId is not { } adminId)
        {
            return Result.Failure<MailingPreviewDto>(UserErrors.NotAuthorized);
        }

        var firstName = await context.Users.AsNoTracking().Where(u => u.Id == adminId).Select(u => u.FirstName)
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false) ?? string.Empty;

        var email = composer.Compose(
            Truncate(query.Subject, Mailing.MaxSubjectLength),
            Truncate(query.Preheader, Mailing.MaxPreheaderLength),
            Truncate(query.Body, Mailing.MaxBodyLength),
            adminId,
            firstName,
            DateTimeOffset.UtcNow);
        return new MailingPreviewDto(email.Subject, email.Html);
    }

    private static string Truncate(string? value, int max) =>
        value is null ? string.Empty : value.Length <= max ? value : value[..max];
}

internal sealed class CountMailingAudienceQueryHandler(IApplicationDbContext context, ICurrentUser currentUser, IMailingSettings settings)
    : IQueryHandler<CountMailingAudienceQuery, MailingAudienceCountDto>
{
    public async Task<Result<MailingAudienceCountDto>> Handle(CountMailingAudienceQuery query, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAdmin || currentUser.UserId is not { } adminId)
        {
            return Result.Failure<MailingAudienceCountDto>(UserErrors.NotAuthorized);
        }

        var count = await MailingAudiences.Users(context, query.Audience, adminId)
            .CountAsync(cancellationToken).ConfigureAwait(false);

        return new MailingAudienceCountDto
        {
            Count = count,
            PerMinute = settings.PerMinute,
            DailyLimit = settings.DailyLimit,
            SentLast24Hours = await MailingCounts.SentLast24HoursAsync(context, DateTimeOffset.UtcNow, cancellationToken).ConfigureAwait(false)
        };
    }
}
