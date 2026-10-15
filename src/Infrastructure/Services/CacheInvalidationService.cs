using Application.Common.Constants;
using Application.Common.Interfaces;

using Domain.Entities;
using Domain.Enums;

namespace Infrastructure.Services;

/// <summary>
/// Implementation of ICacheInvalidationService.
/// Centralizes cache invalidation logic for maintainability: drops entries from the in-process
/// cache and, for changes visible on public pages, queues a CDN purge.
/// </summary>
public sealed class CacheInvalidationService : ICacheInvalidationService
{
    private readonly ICacheService _cache;
    private readonly ICdnCacheInvalidator _cdn;

    public CacheInvalidationService(ICacheService cache, ICdnCacheInvalidator cdn)
    {
        _cache = cache;
        _cdn = cdn;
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
    public void InvalidateQuiz(Quiz quiz, bool wasPublic = false)
    {
        ArgumentNullException.ThrowIfNull(quiz);

        InvalidateQuiz(quiz.Id);

        // PendingApproval covers an owner edit that just sent a public quiz back to review. It also
        // purges for a first submission, which costs one extra purge and nothing else.
        if (wasPublic || quiz.PublicationStatus is PublicationStatus.Approved or PublicationStatus.PendingApproval)
        {
            _cdn.PurgeQuiz(quiz.Id, quiz.OwnerId);
        }
    }

    /// <inheritdoc />
    public void InvalidateAllQuizzes()
    {
        _cache.RemoveByPrefix(CacheKeys.QuizPrefix);
        InvalidatePublicQuizzes();
        InvalidateSeasons();
        InvalidateProfiles();
        _cdn.PurgeEverything();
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
    public void InvalidateSeason(string slug)
    {
        InvalidateSeasons();
        _cdn.PurgeSeason(slug);
    }

    /// <inheritdoc />
    public void InvalidateProfiles() => _cache.RemoveByPrefix(CacheKeys.PublicProfilePrefix);

    /// <inheritdoc />
    public void InvalidateUserPublicContent(IReadOnlyCollection<Guid> publicQuizIds, params string?[] usernames)
    {
        ArgumentNullException.ThrowIfNull(publicQuizIds);

        InvalidateProfiles();
        if (publicQuizIds.Count > 0)
        {
            // Quiz pages and list cards show the creator's name.
            foreach (Guid quizId in publicQuizIds)
            {
                _cache.Remove(CacheKeys.Quiz(quizId));
                _cdn.PurgeQuiz(quizId, ownerId: null);
            }

            InvalidatePublicQuizzes();
            InvalidateSeasons();
        }

        _cdn.PurgeProfiles(usernames);
    }

    /// <inheritdoc />
    public void InvalidateBanner()
    {
        _cache.Remove(CacheKeys.ActiveBanner);
        _cdn.PurgeEverything();
    }

    /// <inheritdoc />
    public void InvalidateDailyChallenges() => _cache.RemoveByPrefix(CacheKeys.DailyChallengePrefix);
}
