using System.Diagnostics.CodeAnalysis;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Quizzes.Queries;

/// <summary>
/// Summary DTO for admin quizzes listing (all quizzes across all users/statuses).
/// </summary>
public sealed record AdminQuizSummaryDto
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required PublicationStatus PublicationStatus { get; init; }
    public required Guid? OwnerId { get; init; }
    public required string OwnerName { get; init; }
    public required string OwnerEmail { get; init; }
    public required int SectionCount { get; init; }
    public required int QuestionCount { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    public string? CoverImageThumbUrl { get; init; }
}

/// <summary>
/// Paginated response for all quizzes (admin).
/// </summary>
public sealed record AllQuizzesResponse
{
    public required IReadOnlyList<AdminQuizSummaryDto> Items { get; init; }
    public required int TotalCount { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}

/// <summary>
/// Query to retrieve all quizzes for admin with pagination, search, and status filter.
/// Admin only.
/// </summary>
public sealed record GetAllQuizzesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    PublicationStatus? Status = null
) : IQuery<AllQuizzesResponse>;

internal sealed class GetAllQuizzesQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetAllQuizzesQuery, AllQuizzesResponse>
{
    private const string SystemQuizCreatorName = "Quizlas";

    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Search terms are lower-cased to match the SQL lower() comparison")]
    public async Task<Result<AllQuizzesResponse>> Handle(
        GetAllQuizzesQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);

        var baseQuery = context.Quizzes.AsNoTracking();

        // Apply status filter if provided
        if (query.Status.HasValue)
        {
            baseQuery = baseQuery.Where(q => q.PublicationStatus == query.Status.Value);
        }

        // Apply search filter if provided
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var terms = query.Search.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var term in terms)
            {
                var pattern = $"%{term}%";
                // ToLower(), not ToLowerInvariant(): Npgsql can't translate the invariant variant
#pragma warning disable CA1304, CA1311 // EF translates ToLower() to SQL lower()
                baseQuery = baseQuery.Where(q =>
                    EF.Functions.Like(q.Title.ToLower(), pattern) ||
                    EF.Functions.Like(q.Description.ToLower(), pattern) ||
                    (q.Owner != null && (
                        EF.Functions.Like(q.Owner.FirstName.ToLower(), pattern) ||
                        EF.Functions.Like(q.Owner.LastName.ToLower(), pattern) ||
                        EF.Functions.Like(q.Owner.Email.ToLower(), pattern)
                    )));
#pragma warning restore CA1304, CA1311
            }
        }

        // Get total count for pagination
        var totalCount = await baseQuery
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);

        // Get paginated results ordered by creation date (newest first)
        var quizzes = await baseQuery
            .OrderByDescending(q => q.Created)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(q => new AdminQuizSummaryDto
            {
                Id = q.Id,
                Title = q.Title,
                Description = q.Description,
                PublicationStatus = q.PublicationStatus,
                OwnerId = q.OwnerId,
                OwnerName = q.Owner != null
                    ? $"{q.Owner.FirstName} {q.Owner.LastName}"
                    : SystemQuizCreatorName,
                OwnerEmail = q.Owner != null
                    ? q.Owner.Email
                    : "",
                SectionCount = q.Sections.Count,
                QuestionCount = q.Sections.Sum(s => s.Questions.Count),
                CreatedAt = q.Created,
                CoverImageThumbUrl = q.CoverImageThumbUrl
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new AllQuizzesResponse
        {
            Items = quizzes,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }
}