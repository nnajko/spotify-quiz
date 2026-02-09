using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Quizzes.Queries;

public sealed record GetQuizzesQuery : IQuery<IReadOnlyList<QuizDto>>;

internal sealed class GetQuizzesQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetQuizzesQuery, IReadOnlyList<QuizDto>>
{
    public async Task<Result<IReadOnlyList<QuizDto>>> Handle(GetQuizzesQuery query, CancellationToken cancellationToken = default)
    {
        var quizzes = await context.Quizzes
            .AsNoTracking()
            .Include(x => x.Sections)
            .ThenInclude(x => x.Questions)
            .Select(x => new QuizDto
            {
                Id = x.Id,
                Title = x.Title,
                Description = x.Description,
                DecisiveQuestion = x.DecisiveQuestion,
                DecisiveAnswer = x.DecisiveAnswer,
                IsPublic = x.IsPublic,
                PublicationStatus = x.PublicationStatus.ToString(),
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