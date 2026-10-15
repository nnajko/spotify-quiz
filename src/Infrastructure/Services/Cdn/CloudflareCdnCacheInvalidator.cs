using Application.Common.Interfaces;

namespace Infrastructure.Services.Cdn;

/// <summary>Queues Cloudflare purges; <see cref="CloudflareCachePurgeWorker"/> batches and sends them.</summary>
internal sealed class CloudflareCdnCacheInvalidator(CdnPurgeQueue queue, CdnPurgeUrls urls) : ICdnCacheInvalidator
{
    public void PurgeQuiz(Guid quizId, Guid? ownerId) =>
        queue.Enqueue(new CdnPurgeRequest(
            [.. urls.ForQuiz(quizId)],
            ownerId is { } owner ? [owner] : [],
            Everything: false));

    public void PurgeSeason(string slug) =>
        queue.Enqueue(new CdnPurgeRequest([.. urls.ForSeason(slug)], [], Everything: false));

    public void PurgeProfiles(params string?[] usernames)
    {
        string[] profileUrls = [.. urls.ForProfiles(usernames ?? [])];
        if (profileUrls.Length > 0)
        {
            queue.Enqueue(new CdnPurgeRequest(profileUrls, [], Everything: false));
        }
    }

    public void PurgeEverything() => queue.Enqueue(new CdnPurgeRequest([], [], Everything: true));
}

/// <summary>Used when Cloudflare isn't configured: nothing is purged.</summary>
internal sealed class NoOpCdnCacheInvalidator : ICdnCacheInvalidator
{
    public static readonly NoOpCdnCacheInvalidator Instance = new();

    public void PurgeQuiz(Guid quizId, Guid? ownerId)
    {
    }

    public void PurgeSeason(string slug)
    {
    }

    public void PurgeProfiles(params string?[] usernames)
    {
    }

    public void PurgeEverything()
    {
    }
}
