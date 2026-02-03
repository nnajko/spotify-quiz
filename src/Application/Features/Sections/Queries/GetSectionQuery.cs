using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Sections.Queries;

public sealed record GetSectionQuery : IQuery<SectionDto>
{
    public required Guid Id { get; init; }
}

internal sealed class GetSectionQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetSectionQuery, SectionDto>
{
    public async Task<Result<SectionDto>> Handle(GetSectionQuery query, CancellationToken cancellationToken = default)
    {
        var section = await context.Sections
            .AsNoTracking()
            .Include(x => x.Questions)
            .Where(x => x.Id == query.Id)
            .Select(x => new SectionDto
            {
                Id = x.Id,
                Title = x.Title,
                Description = x.Description,
                Questions = x.Questions.Select(q => new QuestionDto
                {
                    Id = q.Id,
                    SongId = q.SongId,
                    Question = q.SongQuestion,
                    Answer = q.SongAnswer
                }).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return section ?? Result.Failure<SectionDto>(SectionErrors.NotFound);
    }
}
