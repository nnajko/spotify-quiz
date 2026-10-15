using Domain.Entities;

namespace Application.Common.Interfaces;

/// <summary>
/// Provides cache invalidation functionality for the application.
/// Centralizes cache invalidation logic for maintainability: the in-memory API caches here, and the
/// CDN edge cache (through <see cref="ICdnCacheInvalidator"/>) for changes visible on public pages.
/// </summary>
public interface ICacheInvalidationService
{
    /// <summary>
    /// Invalidates all cached public quiz listings.
    /// Should be called when a quiz is approved, rejected, updated, or deleted.
    /// </summary>
    void InvalidatePublicQuizzes();

    /// <summary>
    /// Invalidates the cache for a specific quiz.
    /// Also invalidates related public quiz listings.
    /// </summary>
    /// <param name="quizId">The ID of the quiz to invalidate.</param>
    void InvalidateQuiz(Guid quizId);

    /// <summary>
    /// Like <see cref="InvalidateQuiz(Guid)"/>, and also purges the public pages that show the quiz
    /// from the CDN when the quiz is (or was) public. Call after SaveChanges.
    /// </summary>
    /// <param name="quiz">The saved quiz.</param>
    /// <param name="wasPublic">
    /// Whether the quiz was public before this change, for changes that take it off the site
    /// (unpublish, delete). Quizzes that are approved, or pending approval because an owner edit
    /// sent a public quiz back to review, are purged either way.
    /// </param>
    void InvalidateQuiz(Quiz quiz, bool wasPublic = false);

    /// <summary>
    /// Invalidates every cached quiz and public listing. Used for changes that can affect many
    /// quizzes at once, such as editing a song. Also purges the whole site from the CDN.
    /// </summary>
    void InvalidateAllQuizzes();

    /// <summary>
    /// Invalidates all cached quizzes for a specific user.
    /// </summary>
    /// <param name="userId">The ID of the user whose quizzes should be invalidated.</param>
    void InvalidateUserQuizzes(Guid userId);

    /// <summary>
    /// A rating or favorite changed: drops the quiz itself and the top-rated listings, whose order
    /// depends on ratings. Other listings show counts that may lag until their short TTL expires.
    /// </summary>
    void InvalidateQuizEngagement(Guid quizId);

    /// <summary>Drops every cached season quiz list.</summary>
    void InvalidateSeasons();

    /// <summary>
    /// A season's curated list was saved: drops the cached season lists and purges that season's
    /// page from the CDN.
    /// </summary>
    void InvalidateSeason(string slug);

    /// <summary>Drops every cached public profile.</summary>
    void InvalidateProfiles();

    /// <summary>
    /// A user's public face changed (name, username, deletion): drops cached profiles and public
    /// listings, and purges their profile pages and their public quizzes (which show the creator's
    /// name) from the CDN.
    /// </summary>
    /// <param name="publicQuizIds">The user's approved quizzes.</param>
    /// <param name="usernames">Every username whose profile page changed, e.g. the old and the new.</param>
    void InvalidateUserPublicContent(IReadOnlyCollection<Guid> publicQuizIds, params string?[] usernames);

    /// <summary>
    /// Drops the cached active site banner and purges the whole site from the CDN, since the
    /// banner is part of every page's HTML.
    /// </summary>
    void InvalidateBanner();

    /// <summary>Drops cached daily challenges.</summary>
    void InvalidateDailyChallenges();
}
