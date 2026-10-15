namespace Application.Common.Interfaces;

/// <summary>
/// Purges public pages from the CDN (Cloudflare) edge cache when the content they show changes.
/// Every method only queues the purge and returns immediately: it never throws and never slows the
/// request down. Purges are batched and sent in the background, and are a no-op when no CDN is
/// configured. Call after the database change has been saved.
/// </summary>
public interface ICdnCacheInvalidator
{
    /// <summary>
    /// A public quiz changed (approved, unpublished, edited, deleted): purges its page and the pages
    /// that list quizzes (landing, explore, sitemap, season pages) plus the owner's profile.
    /// </summary>
    /// <param name="quizId">The quiz whose page changed.</param>
    /// <param name="ownerId">The owner, whose profile lists the quiz; null for Quizlas quizzes.</param>
    void PurgeQuiz(Guid quizId, Guid? ownerId);

    /// <summary>A season's curated list changed: purges the season page and the landing page.</summary>
    void PurgeSeason(string slug);

    /// <summary>Purges the profile pages of the given usernames (e.g. both the old and the new one).</summary>
    void PurgeProfiles(params string?[] usernames);

    /// <summary>
    /// Purges the whole site, for changes that show on every page (such as the site banner).
    /// </summary>
    void PurgeEverything();
}
