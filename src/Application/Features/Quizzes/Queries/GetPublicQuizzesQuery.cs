using System.Diagnostics.CodeAnalysis;

using Application.Abstractions.Messaging;
using Application.Common.Constants;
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
    public string? CoverImageUrl { get; init; }
    public string? CoverImageThumbUrl { get; init; }
    public string? CoverImageAuthor { get; init; }
    public string? CoverImageAuthorUrl { get; init; }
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
    string? Search = null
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

        // Try to get from cache first
        var cacheKey = CacheKeys.PublicQuizzes(page, pageSize, query.Search);
        var cachedResult = cacheService.GetValue<PublicQuizzesResponse>(cacheKey);
        if (cachedResult is not null)
        {
            return cachedResult;
        }

        var baseQuery = context.Quizzes
            .AsNoTracking()
            .Where(q => q.PublicationStatus == PublicationStatus.Approved);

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
                CoverImageUrl = q.CoverImageUrl,
                CoverImageThumbUrl = q.CoverImageThumbUrl,
                CoverImageAuthor = q.CoverImageAuthor,
                CoverImageAuthorUrl = q.CoverImageAuthorUrl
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