using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Users.Queries;

public sealed record GetPublicProfileQuery : IQuery<PublicProfileDto>
{
    public required string Username { get; init; }
}

internal sealed class GetPublicProfileQueryHandler(IApplicationDbContext context)
    : IQueryHandler<GetPublicProfileQuery, PublicProfileDto>
{
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Lowercase normalization for slug/username canonicalization")]
    public async Task<Result<PublicProfileDto>> Handle(GetPublicProfileQuery query, CancellationToken cancellationToken = default)
    {
        var normalized = query.Username.Trim().ToLowerInvariant();

        var user = await context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == normalized, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return Result.Failure<PublicProfileDto>(UserErrors.NotFound);
        }

        var quizzes = await context.Quizzes
            .AsNoTracking()
            .Include(q => q.Tags)
            .Where(q => q.OwnerId == user.Id && q.PublicationStatus == PublicationStatus.Approved)
            .OrderByDescending(q => q.Created)
            .Select(q => new PublicQuizSummaryListItemDto
            {
                Id = q.Id,
                Title = q.Title,
                Description = q.Description,
                SectionCount = q.Sections.Count,
                QuestionCount = q.Sections.Sum(s => s.Questions.Count),
                CreatedAt = q.Created,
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

        return new PublicProfileDto
        {
            Username = user.Username!,
            DisplayName = $"{user.FirstName} {user.LastName}".Trim(),
            QuizCount = quizzes.Count,
            Quizzes = quizzes
        };
    }
}
