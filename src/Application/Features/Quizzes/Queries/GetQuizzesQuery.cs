using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Queries;

public sealed record GetQuizzesQuery : IQuery<IReadOnlyList<QuizDto>>;

internal sealed class GetQuizzesQueryHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser
) : IQueryHandler<GetQuizzesQuery, IReadOnlyList<QuizDto>>
{
    // Admins see every user's quizzes here, including all sections and questions. Bound it so the
    // response doesn't grow with the whole database; the paginated /api/admin/quizzes list covers the rest.
    private const int MaxAdminResults = 200;

    public async Task<Result<IReadOnlyList<QuizDto>>> Handle(GetQuizzesQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure<IReadOnlyList<QuizDto>>(UserErrors.NotAuthorized);
        }

        // Owners see only their own quizzes (any status). Admins see everything — they need
        // the cross-user view for moderation. The dedicated /admin endpoints have the same
        // shape but go through their own authorization paths.
        var baseQuery = context.Quizzes.AsNoTracking();
        if (!currentUser.IsAdmin)
        {
            baseQuery = baseQuery.Where(x => x.OwnerId == currentUser.UserId);
        }

        IQueryable<Quiz> orderedQuery = baseQuery.OrderByDescending(x => x.Created);
        if (currentUser.IsAdmin)
        {
            orderedQuery = orderedQuery.Take(MaxAdminResults);
        }

        var quizzes = await orderedQuery
            .Select(x => new QuizDto
            {
                Id = x.Id,
                Title = x.Title,
                Description = x.Description,
                DecisiveQuestion = x.DecisiveQuestion,
                DecisiveAnswer = x.DecisiveAnswer,
                IsPublic = x.IsPublic,
                PublicationStatus = x.PublicationStatus.ToString(),
                Style = x.Style.ToString(),
                CanReplaceSongs = x.SourcePlaylistIds != null,
                RejectionReason = x.RejectionReason,
                OwnerId = x.OwnerId,
                CoverImageUrl = x.CoverImageUrl,
                CoverImageThumbUrl = x.CoverImageThumbUrl,
                CoverImageAuthor = x.CoverImageAuthor,
                CoverImageAuthorUrl = x.CoverImageAuthorUrl,
                Sections = x.Sections.Select(s => new SectionDto
                {
                    Id = s.Id,
                    Title = s.Title,
                    Description = s.Description,
                    Questions = s.Questions.Select(q => new QuestionDto
                    {
                        Id = q.Id,
                        SongId = q.SongId,
                        Question = q.SongQuestion,
                        Answer = q.SongAnswer
                    }).ToList()
                }).ToList()
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return quizzes;
    }
}