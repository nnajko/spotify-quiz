using System.Diagnostics.CodeAnalysis;

using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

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
    public string? CoverImageUrl { get; init; }

    /// <summary>Owner's name, or null for system quizzes (unlike <see cref="OwnerName"/>).</summary>
    public string? OwnerDisplayName { get; init; }

    public required int SongCount { get; init; }
    public required int Plays { get; init; }
    public double? AverageRating { get; init; }
    public required int RatingCount { get; init; }
    public required int OpenReports { get; init; }
    public required QuizStyle QuizStyle { get; init; }

    /// <summary>Music or trivia. For trivia quizzes <see cref="SongCount"/> is the number of questions.</summary>
    public QuizKind Kind { get; init; }

    /// <summary>A party started straight from a playlist (never published).</summary>
    public bool IsPartyOnly { get; init; }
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
    PublicationStatus? Status = null,
    string Sort = "createdOnUtc",
    bool Descending = true
) : IQuery<AllQuizzesResponse>
{
    public static readonly IReadOnlyList<string> SortKeys = ["createdOnUtc", "title", "plays", "rating"];
}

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
        if (!GetAllQuizzesQuery.SortKeys.Contains(query.Sort))
        {
            return Result.Failure<AllQuizzesResponse>(QuizErrors.InvalidSort);
        }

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

        var rows = baseQuery.Select(q => new
        {
            Quiz = q,
            Plays = context.QuizPlaySessions.Count(p => p.QuizId == q.Id)
        });

        rows = (query.Sort, query.Descending) switch
        {
            ("title", false) => rows.OrderBy(r => r.Quiz.Title),
            ("title", true) => rows.OrderByDescending(r => r.Quiz.Title),
            ("plays", false) => rows.OrderBy(r => r.Plays),
            ("plays", true) => rows.OrderByDescending(r => r.Plays),
            ("rating", false) => rows.OrderBy(r => r.Quiz.RatingAverage == null).ThenBy(r => r.Quiz.RatingAverage),
            ("rating", true) => rows.OrderBy(r => r.Quiz.RatingAverage == null).ThenByDescending(r => r.Quiz.RatingAverage),
            (_, false) => rows.OrderBy(r => r.Quiz.Created),
            _ => rows.OrderByDescending(r => r.Quiz.Created)
        };

        var quizzes = await rows
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new AdminQuizSummaryDto
            {
                Id = x.Quiz.Id,
                Title = x.Quiz.Title,
                Description = x.Quiz.Description,
                PublicationStatus = x.Quiz.PublicationStatus,
                OwnerId = x.Quiz.OwnerId,
                OwnerName = x.Quiz.Owner != null
                    ? $"{x.Quiz.Owner.FirstName} {x.Quiz.Owner.LastName}"
                    : SystemQuizCreatorName,
                OwnerEmail = x.Quiz.Owner != null
                    ? x.Quiz.Owner.Email
                    : "",
                SectionCount = x.Quiz.Sections.Count,
                QuestionCount = x.Quiz.Sections.Sum(s => s.Questions.Count),
                CreatedAt = x.Quiz.Created,
                CoverImageThumbUrl = x.Quiz.CoverImageThumbUrl,
                CoverImageUrl = x.Quiz.CoverImageUrl,
                OwnerDisplayName = x.Quiz.Owner != null
                    ? (x.Quiz.Owner.FirstName + " " + x.Quiz.Owner.LastName).Trim()
                    : null,
                SongCount = x.Quiz.Sections.Sum(s => s.Questions.Count + s.TriviaQuestions.Count),
                Kind = x.Quiz.Kind,
                IsPartyOnly = x.Quiz.IsPartyOnly,
                Plays = x.Plays,
                AverageRating = x.Quiz.RatingAverage,
                RatingCount = x.Quiz.RatingCount,
                OpenReports = context.QuizReports.Count(rep => rep.QuizId == x.Quiz.Id && rep.Status == QuizReportStatus.Open),
                QuizStyle = x.Quiz.Style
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