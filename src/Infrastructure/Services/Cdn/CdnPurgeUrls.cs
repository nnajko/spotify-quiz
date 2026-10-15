using Domain.Common;

namespace Infrastructure.Services.Cdn;

/// <summary>
/// The public pages to purge per kind of change. Mirrors the frontend's server-rendered, edge-cached
/// routes: the landing page, explore (and its first paginated pages), quiz pages, profiles, season
/// pages and the sitemap.
/// </summary>
internal sealed class CdnPurgeUrls
{
    /// <summary>Explore pages 2..N carry the same list as page 1 shifted; the site caches pages 1–5.</summary>
    internal const int ExplorePagesToPurge = 5;

    private readonly string _siteUrl;

    public CdnPurgeUrls(string siteUrl)
    {
        _siteUrl = siteUrl.TrimEnd('/');
    }

    /// <summary>
    /// A quiz's page plus every page that lists quizzes. All season pages are included rather than
    /// looking up which lists contain the quiz: five extra URLs are cheaper than a query.
    /// </summary>
    public IEnumerable<string> ForQuiz(Guid quizId)
    {
        yield return Url($"/quiz/{quizId}");
        foreach (string url in Listings())
        {
            yield return url;
        }
    }

    /// <summary>A season page plus the landing page, which promotes the active season.</summary>
    public IEnumerable<string> ForSeason(string slug)
    {
        Season? season = SeasonCatalog.Find(slug);
        if (season is not null)
        {
            yield return Url($"/{season.Slug}");
        }

        yield return Url("/");
    }

    /// <summary>Profile pages; empty or null usernames are skipped.</summary>
    public IEnumerable<string> ForProfiles(IEnumerable<string?> usernames)
    {
        foreach (string? username in usernames)
        {
            if (!string.IsNullOrWhiteSpace(username))
            {
                yield return Url($"/u/{Uri.EscapeDataString(username.Trim())}");
            }
        }
    }

    private IEnumerable<string> Listings()
    {
        yield return Url("/");
        yield return Url("/explore");
        for (int page = 2; page <= ExplorePagesToPurge; page++)
        {
            yield return Url($"/explore?page={page}");
        }

        yield return Url("/sitemap.xml");
        foreach (Season season in SeasonCatalog.All)
        {
            yield return Url($"/{season.Slug}");
        }
    }

    private string Url(string path) => _siteUrl + path;
}
