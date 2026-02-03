using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Questions.Queries;

public sealed record GetQuestionQuery : IQuery<QuestionDto>
{
    public required Guid Id { get; init; }
}

internal sealed class GetQuestionQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetQuestionQuery, QuestionDto>
{
    public async Task<Result<QuestionDto>> Handle(GetQuestionQuery query, CancellationToken cancellationToken = default)
    {
        var question = await context.Questions
            .AsNoTracking()
            .Where(x => x.Id == query.Id)
            .Select(x => new QuestionDto
            {
                Id = x.Id,
                SongId = x.SongId,
                Question = x.SongQuestion,
                Answer = x.SongAnswer
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return question ?? Result.Failure<QuestionDto>(QuestionErrors.NotFound);
    }
}
