using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.Quizzes.Queries;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Queries;

public sealed record GetPublicProfileQuery : IQuery<PublicProfileDto>
{
    public required string Username { get; init; }
}

internal sealed class GetPublicProfileQueryHandler(IApplicationDbContext context, ICacheService cacheService)
    : IQueryHandler<GetPublicProfileQuery, PublicProfileDto>
{
    // Invalidated on username/name changes, account deletion and quiz approve/unpublish/edit.
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Lowercase normalization for slug/username canonicalization")]
    public async Task<Result<PublicProfileDto>> Handle(GetPublicProfileQuery query, CancellationToken cancellationToken = default)
    {
        var normalized = query.Username.Trim().ToLowerInvariant();

        var cacheKey = CacheKeys.PublicProfile(normalized);
        if (cacheService.GetValue<PublicProfileDto>(cacheKey) is { } cached)
        {
            return cached;
        }

        var user = await context.Users
            .AsNoTracking()
            .Where(u => u.Username == normalized)
            .Select(u => new { u.Id, u.Username, u.FirstName, u.LastName, u.Role })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return Result.Failure<PublicProfileDto>(UserErrors.NotFound);
        }

        // Quizzes owned by an admin are publicly credited to Quizlas, so they never show up (or
        // count) on that admin's personal profile.
        var showsQuizzes = PublicQuizSummaryProjection.ShowsOwnerPublicly(user.Role);
        var quizzes = await context.Quizzes
            .AsNoTracking()
            .Where(q => showsQuizzes)
            .Where(q => q.OwnerId == user.Id && q.PublicationStatus == PublicationStatus.Approved)
            .OrderByDescending(q => q.Created)
            .Select(q => new PublicQuizSummaryListItemDto
            {
                Id = q.Id,
                Title = q.Title,
                Description = q.Description,
                SectionCount = q.Sections.Count,
                QuestionCount = q.Sections.Sum(s => s.Questions.Count + s.TriviaQuestions.Count),
                CreatedAt = q.Created,
                CoverImageUrl = q.CoverImageUrl,
                CoverImageThumbUrl = q.CoverImageThumbUrl,
                CoverImageAuthor = q.CoverImageAuthor,
                CoverImageAuthorUrl = q.CoverImageAuthorUrl,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var profile = new PublicProfileDto
        {
            Username = user.Username!,
            DisplayName = $"{user.FirstName} {user.LastName}".Trim(),
            QuizCount = quizzes.Count,
            Quizzes = quizzes
        };

        // Only found profiles are cached, so unknown usernames can't grow the cache.
        cacheService.SetValue(cacheKey, profile, CacheDuration);
        return profile;
    }
}
