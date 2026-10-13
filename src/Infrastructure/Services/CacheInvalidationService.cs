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

        // Also invalidate public quiz listings since they may contain this quiz
        InvalidatePublicQuizzes();
    }

    /// <inheritdoc />
    public void InvalidateAllQuizzes()
    {
        _cache.RemoveByPrefix(CacheKeys.QuizPrefix);
        InvalidatePublicQuizzes();
    }

    /// <inheritdoc />
    public void InvalidateUserQuizzes(Guid userId)
    {
        _cache.RemoveByPrefix(CacheKeys.UserQuizzesPrefix(userId));
    }
}