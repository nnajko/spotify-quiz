using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Reengagement.Queries;

public sealed record GetReengagementPreviewQuery : IQuery<ReengagementPreviewDto>
{
    /// <summary>
    /// Start date; null uses the default (time of the most recent verification).
    /// </summary>
    public DateTimeOffset? Since { get; init; }
}

internal sealed class GetReengagementPreviewQueryHandler(
    IApplicationDbContext context,
    IEmailService emailService,
    IReengagementSettings settings
) : IQueryHandler<GetReengagementPreviewQuery, ReengagementPreviewDto>
{
    internal const int SampleSize = 25;

    // Used only when nobody has ever verified, so there is no better anchor.
    private static readonly TimeSpan FallbackLookback = TimeSpan.FromDays(180);

    // Placeholder token for previews: the rendered link is shown but not usable.
    internal const string PreviewToken = "preview-only";

    public async Task<Result<ReengagementPreviewDto>> Handle(GetReengagementPreviewQuery query, CancellationToken cancellationToken = default)
    {
        if (query.Since > DateTimeOffset.UtcNow)
        {
            return Result.Failure<ReengagementPreviewDto>(ReengagementErrors.SinceInFuture);
        }

        var defaultSince = await ReengagementCandidates.GetLastVerificationAsync(context, cancellationToken)
            .ConfigureAwait(false);
        var since = query.Since ?? defaultSince ?? DateTimeOffset.UtcNow - FallbackLookback;

        var candidates = ReengagementCandidates.Query(context, since);

        var count = await candidates.CountAsync(cancellationToken).ConfigureAwait(false);
        var sample = await candidates
            .OrderBy(c => c.SignedUpOnUtc)
            .Take(SampleSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var excludedWithoutSignupDate = await context.Users
            .AsNoTracking()
            .CountAsync(
                u => u.EmailVerifiedOnUtc == null
                     && u.Role != UserRole.Admin
                     && !context.EmailVerificationTokens.Any(t => t.UserId == u.Id),
                cancellationToken)
            .ConfigureAwait(false);

        var alreadyContacted = await context.ReengagementRecipients
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);

        return new ReengagementPreviewDto
        {
            DefaultSince = defaultSince,
            Since = since,
            Count = count,
            ExcludedWithoutSignupDate = excludedWithoutSignupDate,
            AlreadyContacted = alreadyContacted,
            Sample = sample,
            PreviewSv = emailService.RenderReengagementEmail("Anna", PreviewToken, settings.TokenValidityDays, "sv"),
            PreviewEn = emailService.RenderReengagementEmail("Anna", PreviewToken, settings.TokenValidityDays, "en"),
            TokenValidityDays = settings.TokenValidityDays,
            BatchSize = settings.BatchSize,
            BatchIntervalMinutes = settings.BatchIntervalMinutes
        };
    }
}
