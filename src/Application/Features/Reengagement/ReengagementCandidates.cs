using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace Application.Features.Reengagement;

/// <summary>
/// Selects users eligible for the re-engagement email: unverified, not admins, never contacted
/// before, and signed up on/after <c>since</c>. Users without any verification token are left out:
/// their <c>CreatedOnUtc</c> was backfilled without a reliable source (see the migration).
/// </summary>
internal static class ReengagementCandidates
{
    public static IQueryable<ReengagementCandidateDto> Query(IApplicationDbContext context, DateTimeOffset since)
    {
        return context.Users
            .AsNoTracking()
            .Where(u => u.EmailVerifiedOnUtc == null
                        && u.Role != UserRole.Admin
                        && u.CreatedOnUtc >= since
                        && context.EmailVerificationTokens.Any(t => t.UserId == u.Id)
                        && !context.ReengagementRecipients.Any(r => r.UserId == u.Id))
            .Select(u => new ReengagementCandidateDto
            {
                UserId = u.Id,
                Email = u.Email,
                FirstName = u.FirstName,
                Language = u.LanguagePreference,
                SignedUpOnUtc = u.CreatedOnUtc
            });
    }

    /// <summary>
    /// When the most recent user verified their email: roughly the last time verification
    /// emails were still being delivered, so a sensible default start date.
    /// </summary>
    public static Task<DateTimeOffset?> GetLastVerificationAsync(IApplicationDbContext context, CancellationToken cancellationToken)
    {
        return context.Users
            .AsNoTracking()
            .Where(u => u.EmailVerifiedOnUtc != null && u.Role != UserRole.Admin)
            .MaxAsync(u => u.EmailVerifiedOnUtc, cancellationToken);
    }
}
