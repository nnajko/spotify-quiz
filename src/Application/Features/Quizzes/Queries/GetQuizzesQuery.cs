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
    public async Task<Result<IReadOnlyList<QuizDto>>> Handle(GetQuizzesQuery query, CancellationToken cancellationToken = default)
    {
        if (currentUser.UserId is null)
        {
            return Result.Failure<IReadOnlyList<QuizDto>>(UserErrors.NotAuthorized);
        }

        // "My quizzes": only the caller's own quizzes (any status), for admins too. Admins find
        // other users' quizzes in the paginated /api/admin/quizzes list.
        var quizzes = await context.Quizzes
            .AsNoTracking()
            .Where(x => x.OwnerId == currentUser.UserId)
            .OrderByDescending(x => x.Created)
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