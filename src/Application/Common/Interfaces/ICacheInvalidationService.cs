namespace Application.Common.Interfaces;

/// <summary>
/// Provides cache invalidation functionality for the application.
/// Centralizes cache invalidation logic for maintainability.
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
    /// Invalidates every cached quiz and public listing. Used for changes that can affect many
    /// quizzes at once, such as editing a song.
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

    /// <summary>Drops every cached public profile.</summary>
    void InvalidateProfiles();

    /// <summary>Drops the cached active site banner.</summary>
    void InvalidateBanner();

    /// <summary>Drops cached daily challenges.</summary>
    void InvalidateDailyChallenges();
}
