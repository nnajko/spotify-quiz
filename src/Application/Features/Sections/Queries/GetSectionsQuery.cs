using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Sections.Queries;

public sealed record GetSectionsQuery : IQuery<IReadOnlyList<SectionDto>>;

internal sealed class GetSectionsQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetSectionsQuery, IReadOnlyList<SectionDto>>
{
    public async Task<Result<IReadOnlyList<SectionDto>>> Handle(GetSectionsQuery query, CancellationToken cancellationToken = default)
    {
        var sections = await context.Sections
            .AsNoTracking()
            .Include(x => x.Questions)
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
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        
        return sections;
    }
}