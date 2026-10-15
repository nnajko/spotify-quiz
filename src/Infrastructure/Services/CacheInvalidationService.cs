using Application.Common.Constants;
using Application.Common.Interfaces;

namespace Infrastructure.Services;

/// <summary>
/// Implementation of ICacheInvalidationService.
/// Centralizes cache invalidation logic for maintainability.
/// </summary>
public sealed class CacheInvalidationService : ICacheInvalidationService
{
    private readonly ICacheService _cache;

    public CacheInvalidationService(ICacheService cache)
    {
        _cache = cache;
    }

    /// <inheritdoc />
    public void InvalidatePublicQuizzes()
    {
        _cache.RemoveByPrefix(CacheKeys.PublicQuizzesPrefix);
    }

    /// <inheritdoc />
    public void InvalidateQuiz(Guid quizId)
    {
        // Remove the specific quiz cache
        _cache.Remove(CacheKeys.Quiz(quizId));

        // Also invalidate listings that may contain this quiz: public lists, season lists and
        // creator profiles (approve/unpublish/edit/delete all change what they show).
        InvalidatePublicQuizzes();
        InvalidateSeasons();
        InvalidateProfiles();
    }

    /// <inheritdoc />
    public void InvalidateAllQuizzes()
    {
        _cache.RemoveByPrefix(CacheKeys.QuizPrefix);
        InvalidatePublicQuizzes();
        InvalidateSeasons();
        InvalidateProfiles();
    }

    /// <inheritdoc />
    public void InvalidateUserQuizzes(Guid userId)
    {
        _cache.RemoveByPrefix(CacheKeys.UserQuizzesPrefix(userId));
    }

    /// <inheritdoc />
    public void InvalidateQuizEngagement(Guid quizId)
    {
        _cache.Remove(CacheKeys.Quiz(quizId));
        _cache.RemoveByPrefix(CacheKeys.PublicQuizzesTopRatedPrefix);
    }

    /// <inheritdoc />
    public void InvalidateSeasons() => _cache.RemoveByPrefix(CacheKeys.SeasonQuizzesPrefix);

    /// <inheritdoc />
    public void InvalidateProfiles() => _cache.RemoveByPrefix(CacheKeys.PublicProfilePrefix);

    /// <inheritdoc />
    public void InvalidateBanner() => _cache.Remove(CacheKeys.ActiveBanner);

    /// <inheritdoc />
    public void InvalidateDailyChallenges() => _cache.RemoveByPrefix(CacheKeys.DailyChallengePrefix);
}
