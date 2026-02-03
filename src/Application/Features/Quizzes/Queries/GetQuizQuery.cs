using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Queries;

public sealed record GetQuizQuery : IQuery<QuizDto>
{
    public required Guid Id { get; init; }
}

internal sealed class GetQuizQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetQuizQuery, QuizDto>
{
    public async Task<Result<QuizDto>> Handle(GetQuizQuery query, CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .AsNoTracking()
            .Include(x => x.Sections)
            .ThenInclude(x => x.Questions)
            .Where(x => x.Id == query.Id)
            .Select(x => new QuizDto
            {
                Id = x.Id,
                Title = x.Title,
                Description = x.Description,
                DecisiveQuestion = x.DecisiveQuestion,
                DecisiveAnswer = x.DecisiveAnswer,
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
            .FirstOrDefaultAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        
        return quiz ?? Result.Failure<QuizDto>(QuizErrors.NotFound);
    }
}