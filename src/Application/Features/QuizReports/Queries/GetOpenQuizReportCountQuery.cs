using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.QuizReports.Queries;

/// <summary>
/// Number of open reports, for the admin navbar badge.
/// </summary>
public sealed record GetOpenQuizReportCountQuery : IQuery<OpenReportCountDto>;

internal sealed class GetOpenQuizReportCountQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetOpenQuizReportCountQuery, OpenReportCountDto>
{
    public async Task<Result<OpenReportCountDto>> Handle(GetOpenQuizReportCountQuery query, CancellationToken cancellationToken = default)
    {
        var count = await context.QuizReports
            .CountAsync(r => r.Status == QuizReportStatus.Open, cancellationToken)
            .ConfigureAwait(false);
        return new OpenReportCountDto { Count = count };
    }
}
