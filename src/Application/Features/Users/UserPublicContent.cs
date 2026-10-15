using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

namespace Application.Features.Users;

/// <summary>What a user shows on public pages: their profile and their approved quizzes.</summary>
internal static class UserPublicContent
{
    /// <summary>
    /// The user's approved quizzes, whose pages show the creator's name and profile link. Load
    /// before deleting the user: quizzes keep existing without an owner.
    /// </summary>
    public static async Task<List<Guid>> LoadPublicQuizIdsAsync(
        IApplicationDbContext context,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await context.Quizzes
            .AsNoTracking()
            .Where(q => q.OwnerId == userId && q.PublicationStatus == PublicationStatus.Approved)
            .Select(q => q.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
