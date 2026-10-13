using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Quizzes.Queries;

/// <summary>
/// Lightweight DTO for displaying public quizzes on the landing page.
/// </summary>
public sealed record PublicQuizSummaryDto
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required int SectionCount { get; init; }
    public required int QuestionCount { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    /// <summary>When the quiz was last approved for publication; content edits require re-approval, so this marks the last public content change (sitemap lastmod).</summary>
    public DateTimeOffset? PublishedAt { get; init; }
    public required string CreatorName { get; init; }
    /// <summary>Creator's public profile username, if they've claimed one.</summary>
    public string? CreatorUsername { get; init; }
    public string? CoverImageUrl { get; init; }
    public string? CoverImageThumbUrl { get; init; }
    public string? CoverImageAuthor { get; init; }
    public string? CoverImageAuthorUrl { get; init; }
    public IReadOnlyList<TagDto> Tags { get; init; } = [];

    /// <summary>Average star rating across all votes. Null when fewer than 3 votes exist.</summary>
    public double? RatingAverage { get; init; }

    /// <summary>Total number of star ratings on this quiz.</summary>
    public int RatingCount { get; init; }

    /// <summary>Total number of users who have favorited this quiz.</summary>
    public int FavoriteCount { get; init; }
}

/// <summary>
/// Paginated response for public quizzes.
/// </summary>
public sealed record PublicQuizzesResponse
{
    public required IReadOnlyList<PublicQuizSummaryDto> Items { get; init; }
    public required int TotalCount { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}

public enum PublicQuizSort
{
    Latest = 0,
    TopRated = 1
}

/// <summary>
/// Query to retrieve publicly visible quizzes with pagination, search, tag filter, and sort.
/// </summary>
public sealed record GetPublicQuizzesQuery(
    int Page = 1,
    int PageSize = 12,
    string? Search = null,
    IReadOnlyList<Guid>? TagIds = null,
    PublicQuizSort Sort = PublicQuizSort.Latest
) : IQuery<PublicQuizzesResponse>;

internal sealed class GetPublicQuizzesQueryHandler(
    IApplicationDbContext context,
    ICacheService cacheService
) : IQueryHandler<GetPublicQuizzesQuery, PublicQuizzesResponse>
{
    private const string SystemQuizCreatorName = "Quizlas";
    private const int MinRatingsForAverage = 3;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private const int MaxSearchLength = 100;
    private const int MaxSearchTerms = 5;

    public async Task<Result<PublicQuizzesResponse>> Handle(
        GetPublicQuizzesQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);

        var terms = ParseSearchTerms(query.Search);

        // Only unsearched listings are cached: search text is free-form, so caching it would let
        // callers grow the cache without bound. Tag IDs and sort are part of the key so different
        // filters get different cache entries.
        var tagIds = query.TagIds is { Count: > 0 } ? query.TagIds.OrderBy(g => g).ToArray() : null;
        var tagSuffix = tagIds is null ? string.Empty : "|tags=" + string.Join(',', tagIds);
        var sortSuffix = "|sort=" + query.Sort;
        var cacheKey = terms is null
            ? CacheKeys.PublicQuizzes(page, pageSize, searchTerm: null) + tagSuffix + sortSuffix
            : null;
        if (cacheKey is not null)
        {
            var cachedResult = cacheService.GetValue<PublicQuizzesResponse>(cacheKey);
            if (cachedResult is not null)
            {
                return cachedResult;
            }
        }

        var baseQuery = context.Quizzes
            .AsNoTracking()
            .Where(q => q.PublicationStatus == PublicationStatus.Approved);

        if (tagIds is not null)
        {
            baseQuery = baseQuery.Where(q => q.Tags.Any(t => tagIds.Contains(t.Id)));
        }

        // Apply search filter if provided. Split into terms so "rock johan" matches quizzes
        // where both words appear across any searchable field (title, description, creator
        // first/last name). Use ToLower() (not ToLowerInvariant — EF can't translate the
        // invariant variant) so the LIKE is case-insensitive across providers.
#pragma warning disable CA1304, CA1311 // Specify CultureInfo / culture — EF translates ToLower() to SQL LOWER()
        if (terms is not null)
        {
            foreach (var term in terms)
            {
                var pattern = $"%{EscapeLikePattern(term)}%";
                baseQuery = baseQuery.Where(q =>
                    EF.Functions.Like(q.Title.ToLower(), pattern, LikeEscapeChar) ||
                    EF.Functions.Like(q.Description.ToLower(), pattern, LikeEscapeChar) ||
                    (q.Owner != null && (
                        EF.Functions.Like(q.Owner.FirstName.ToLower(), pattern, LikeEscapeChar) ||
                        EF.Functions.Like(q.Owner.LastName.ToLower(), pattern, LikeEscapeChar)
                    )));
            }
        }
#pragma warning restore CA1304, CA1311

        // For TopRated sort, only include quizzes with at least the display threshold of votes —
        // otherwise a quiz with one 5★ rating would dominate. Uses the denormalized
        // RatingCount column maintained by the rate/unrate handlers.
        if (query.Sort == PublicQuizSort.TopRated)
        {
            baseQuery = baseQuery.Where(q => q.RatingCount >= MinRatingsForAverage);
        }

        // Get total count for pagination
        var totalCount = await baseQuery
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);

        // Sort: TopRated → denormalized average desc, then count desc as tiebreaker; Latest
        // → Created desc. Reading from indexed columns avoids correlated subqueries.
        var orderedQuery = query.Sort == PublicQuizSort.TopRated
            ? baseQuery
                .OrderByDescending(q => q.RatingAverage)
                .ThenByDescending(q => q.RatingCount)
                .ThenByDescending(q => q.Created)
            : baseQuery
                .OrderByDescending(q => q.Created);

        var quizzes = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(q => new PublicQuizSummaryDto
            {
                Id = q.Id,
                Title = q.Title,
                Description = q.Description,
                SectionCount = q.Sections.Count,
                QuestionCount = q.Sections.Sum(s => s.Questions.Count),
                CreatedAt = q.Created,
                PublishedAt = q.ReviewedAt,
                CreatorName = q.Owner != null
                    ? $"{q.Owner.FirstName} {q.Owner.LastName}"
                    : SystemQuizCreatorName,
                CreatorUsername = q.Owner != null ? q.Owner.Username : null,
                CoverImageUrl = q.CoverImageUrl,
                CoverImageThumbUrl = q.CoverImageThumbUrl,
                CoverImageAuthor = q.CoverImageAuthor,
                CoverImageAuthorUrl = q.CoverImageAuthorUrl,
                Tags = q.Tags
                    .OrderBy(t => t.Name)
                    .Select(t => new TagDto { Id = t.Id, Slug = t.Slug, Name = t.Name, IsActive = t.IsActive })
                    .ToList(),
                RatingCount = q.RatingCount,
                RatingAverage = q.RatingCount >= MinRatingsForAverage ? q.RatingAverage : null,
                FavoriteCount = q.Favorites.Count
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var response = new PublicQuizzesResponse
        {
            Items = quizzes,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };

        if (cacheKey is not null)
        {
            cacheService.SetValue(cacheKey, response, CacheDuration);
        }

        return response;
    }

    private const string LikeEscapeChar = "\\";

    /// <summary>
    /// Lower-cases and splits the search into at most <see cref="MaxSearchTerms"/> terms, capped at
    /// <see cref="MaxSearchLength"/> characters. Returns null when there is nothing to search for.
    /// </summary>
    private static string[]? ParseSearchTerms(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return null;
        }

        var trimmed = search.Trim();
        if (trimmed.Length > MaxSearchLength)
        {
            trimmed = trimmed[..MaxSearchLength];
        }

#pragma warning disable CA1308 // Lower-case to match the SQL LOWER() comparison
        var terms = trimmed.ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.Ordinal)
            .Take(MaxSearchTerms)
            .ToArray();
#pragma warning restore CA1308

        return terms.Length == 0 ? null : terms;
    }

    /// <summary>Escapes LIKE wildcards so a search for "100%" matches literally.</summary>
    private static string EscapeLikePattern(string term) =>
        term.Replace(LikeEscapeChar, LikeEscapeChar + LikeEscapeChar, StringComparison.Ordinal)
            .Replace("%", LikeEscapeChar + "%", StringComparison.Ordinal)
            .Replace("_", LikeEscapeChar + "_", StringComparison.Ordinal);
}