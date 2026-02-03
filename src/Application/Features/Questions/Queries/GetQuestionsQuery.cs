using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Questions.Queries;

public sealed record GetQuestionsQuery : IQuery<IReadOnlyList<QuestionDto>>;

internal sealed class GetQuestionsQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetQuestionsQuery, IReadOnlyList<QuestionDto>>
{
    public async Task<Result<IReadOnlyList<QuestionDto>>> Handle(GetQuestionsQuery query, CancellationToken cancellationToken = default)
    {
        var questions = await context.Questions
            .AsNoTracking()
            .Select(x => new QuestionDto
            {
                Id = x.Id,
                SongId = x.SongId,
                Question = x.SongQuestion,
                Answer = x.SongAnswer
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        
        return questions;
    }
}