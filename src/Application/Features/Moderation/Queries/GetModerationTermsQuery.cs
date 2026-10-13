using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Moderation.Queries;

/// <summary>
/// Admin-managed deny and allow terms. Admin only (enforced at the endpoint).
/// </summary>
public sealed record GetModerationTermsQuery : IQuery<IReadOnlyList<ModerationTermDto>>;

internal sealed class GetModerationTermsQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetModerationTermsQuery, IReadOnlyList<ModerationTermDto>>
{
    public async Task<Result<IReadOnlyList<ModerationTermDto>>> Handle(GetModerationTermsQuery query, CancellationToken cancellationToken = default)
    {
        var terms = await context.ModerationTerms
            .AsNoTracking()
            .OrderBy(t => t.Kind)
            .ThenBy(t => t.Term)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<ModerationTermDto> result = terms.Select(ModerationTermMapper.ToDto).ToList();
        return Result.Success(result);
    }
}

internal static class ModerationTermMapper
{
    public static ModerationTermDto ToDto(Domain.Entities.ModerationTerm term) =>
        new()
        {
            Id = term.Id,
            Term = term.Term,
            Kind = term.Kind.ToString(),
            Note = term.Note,
            CreatedAt = term.Created
        };
}
