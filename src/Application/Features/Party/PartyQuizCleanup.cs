using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

namespace Application.Features.Party;

/// <summary>
/// Deletes party-only quizzes together with the sections and questions each party created for
/// itself. Songs are shared with other quizzes and stay. Used by the daily retention job (parties
/// older than 30 days) and when an account is deleted.
/// </summary>
internal static class PartyQuizCleanup
{
    /// <returns>How many parties were deleted.</returns>
    internal static async Task<int> DeleteAsync(
        IApplicationDbContext context,
        IQueryable<Quiz> quizzes,
        CancellationToken cancellationToken)
    {
        var parties = await quizzes
            .Where(q => q.IsPartyOnly)
            .Include(q => q.Sections)
            .ThenInclude(s => s.Questions)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (parties.Count == 0)
        {
            return 0;
        }

        var sections = parties.SelectMany(q => q.Sections).Distinct().ToList();
        var questions = sections.SelectMany(s => s.Questions).Distinct().ToList();

        context.Questions.RemoveRange(questions);
        context.Sections.RemoveRange(sections);
        context.Quizzes.RemoveRange(parties);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return parties.Count;
    }
}
