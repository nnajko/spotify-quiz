using Application.Abstractions.Messaging;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Contact.Queries;

public sealed record GetUnreadContactMessagesCountQuery : IQuery<int>;

internal sealed class GetUnreadContactMessagesCountQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetUnreadContactMessagesCountQuery, int>
{
    public async Task<Result<int>> Handle(
        GetUnreadContactMessagesCountQuery query,
        CancellationToken cancellationToken = default)
    {
        var count = await context.ContactMessages
            .CountAsync(x => !x.IsRead, cancellationToken)
            .ConfigureAwait(false);

        return count;
    }
}
