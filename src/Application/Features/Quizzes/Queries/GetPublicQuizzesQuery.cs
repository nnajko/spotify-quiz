using System.Diagnostics.CodeAnalysis;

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
    public required string CreatorName { get; init; }
    /// <summary>Creator's public profile username, if they've claimed one.</summary>
    public string? CreatorUsername { get; init; }
    public string? CoverImageUrl { get; init; }
    public string? CoverImageThumbUrl { get; init; }
    public string? CoverImageAuthor { get; init; }
    public string? CoverImageAuthorUrl { get; init; }
    public IReadOnlyList<TagDto> Tags { get; init; } = [];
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

/// <summary>
/// Query to retrieve publicly visible quizzes with pagination and search.
/// </summary>
public sealed record GetPublicQuizzesQuery(
    int Page = 1,
    int PageSize = 12,
    string? Search = null,
    IReadOnlyList<Guid>? TagIds = null
) : IQuery<PublicQuizzesResponse>;

internal sealed class GetPublicQuizzesQueryHandler(
    IApplicationDbContext context,
    ICacheService cacheService
) : IQueryHandler<GetPublicQuizzesQuery, PublicQuizzesResponse>
{
    private const string SystemQuizCreatorName = "Quizlas";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "ToLowerInvariant is used in EF Core expression trees, translated to SQL LOWER()")]
    public async Task<Result<PublicQuizzesResponse>> Handle(
        GetPublicQuizzesQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);

        // Tag IDs are part of the cache key so different filters get different cache entries.
        var tagIds = query.TagIds is { Count: > 0 } ? query.TagIds.OrderBy(g => g).ToArray() : null;
        var tagSuffix = tagIds is null ? string.Empty : "|tags=" + string.Join(',', tagIds);
        var cacheKey = CacheKeys.PublicQuizzes(page, pageSize, query.Search) + tagSuffix;
        var cachedResult = cacheService.GetValue<PublicQuizzesResponse>(cacheKey);
        if (cachedResult is not null)
        {
            return cachedResult;
        }

        var baseQuery = context.Quizzes
            .AsNoTracking()
            .Where(q => q.PublicationStatus == PublicationStatus.Approved);

        if (tagIds is not null)
        {
            baseQuery = baseQuery.Where(q => q.Tags.Any(t => tagIds.Contains(t.Id)));
        }

        // Apply search filter if provided
        // Split into individual terms so "rock johan" matches quizzes where both words appear
        // across any searchable field (title, description, creator first/last name)
        // ToLower() on both sides ensures case-insensitive matching without Npgsql dependency
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var terms = query.Search.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var term in terms)
            {
                var pattern = $"%{term}%";
                baseQuery = baseQuery.Where(q =>
                    EF.Functions.Like(q.Title.ToLowerInvariant(), pattern) ||
                    EF.Functions.Like(q.Description.ToLowerInvariant(), pattern) ||
                    (q.Owner != null && (
                        EF.Functions.Like(q.Owner.FirstName.ToLowerInvariant(), pattern) ||
                        EF.Functions.Like(q.Owner.LastName.ToLowerInvariant(), pattern)
                    )));
            }
        }

        // Get total count for pagination
        var totalCount = await baseQuery
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);

        // Get paginated results
        var quizzes = await baseQuery
            .OrderByDescending(q => q.Created)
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
                    .ToList()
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

        // Cache the result
        cacheService.SetValue(cacheKey, response, CacheDuration);

        return response;
    }
}