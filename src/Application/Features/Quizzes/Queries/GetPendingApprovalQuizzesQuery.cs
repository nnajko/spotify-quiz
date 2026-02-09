using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Quizzes.Queries;

/// <summary>
/// Summary DTO for quizzes pending approval.
/// </summary>
public sealed record PendingApprovalQuizDto
{
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required int SectionCount { get; init; }
    public required int QuestionCount { get; init; }
    public required DateTimeOffset SubmittedAt { get; init; }
    public required Guid OwnerId { get; init; }
    public required string OwnerName { get; init; }
    public required string OwnerEmail { get; init; }
    public string? CoverImageThumbUrl { get; init; }
}

/// <summary>
/// Paginated response for pending approval quizzes.
/// </summary>
public sealed record PendingApprovalQuizzesResponse
{
    public required IReadOnlyList<PendingApprovalQuizDto> Items { get; init; }
    public required int TotalCount { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}

/// <summary>
/// Query to retrieve quizzes pending admin approval.
/// Admin only.
/// </summary>
public sealed record GetPendingApprovalQuizzesQuery(
    int Page = 1,
    int PageSize = 20
) : IQuery<PendingApprovalQuizzesResponse>;

internal sealed class GetPendingApprovalQuizzesQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetPendingApprovalQuizzesQuery, PendingApprovalQuizzesResponse>
{
    public async Task<Result<PendingApprovalQuizzesResponse>> Handle(
        GetPendingApprovalQuizzesQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 50);

        var baseQuery = context.Quizzes
            .AsNoTracking()
            .Where(q => q.PublicationStatus == PublicationStatus.PendingApproval);

        // Get total count for pagination
        var totalCount = await baseQuery
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);

        // Get paginated results ordered by submission date (Created, since LastModified is when it was submitted)
        var quizzes = await baseQuery
            .OrderBy(q => q.LastModified) // Oldest first (FIFO for review)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(q => new PendingApprovalQuizDto
            {
                Id = q.Id,
                Title = q.Title,
                Description = q.Description,
                SectionCount = q.Sections.Count,
                QuestionCount = q.Sections.Sum(s => s.Questions.Count),
                SubmittedAt = q.LastModified,
                OwnerId = q.OwnerId!.Value,
                OwnerName = q.Owner != null
                    ? $"{q.Owner.FirstName} {q.Owner.LastName}"
                    : "Unknown",
                OwnerEmail = q.Owner != null
                    ? q.Owner.Email
                    : "Unknown",
                CoverImageThumbUrl = q.CoverImageThumbUrl
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PendingApprovalQuizzesResponse
        {
            Items = quizzes,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }
}
