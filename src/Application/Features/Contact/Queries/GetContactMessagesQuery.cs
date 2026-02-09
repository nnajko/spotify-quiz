using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Contact.Queries;

public sealed record GetContactMessagesQuery : IQuery<ContactMessagesResponse>
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
}

internal sealed class GetContactMessagesQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetContactMessagesQuery, ContactMessagesResponse>
{
    public async Task<Result<ContactMessagesResponse>> Handle(
        GetContactMessagesQuery query,
        CancellationToken cancellationToken = default)
    {
        var totalCount = await context.ContactMessages.CountAsync(cancellationToken).ConfigureAwait(false);
        var unreadCount = await context.ContactMessages.CountAsync(x => !x.IsRead, cancellationToken).ConfigureAwait(false);

        var items = await context.ContactMessages
            .AsNoTracking()
            .OrderByDescending(x => x.Created)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(x => new ContactMessageDto
            {
                Id = x.Id,
                Email = x.Email,
                Message = x.Message,
                ClientIp = x.ClientIp,
                IsRead = x.IsRead,
                ReadAt = x.ReadAt,
                Created = x.Created
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var totalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize);

        return new ContactMessagesResponse
        {
            Items = items,
            TotalCount = totalCount,
            UnreadCount = unreadCount,
            Page = query.Page,
            PageSize = query.PageSize,
            TotalPages = totalPages,
            HasNextPage = query.Page < totalPages,
            HasPreviousPage = query.Page > 1
        };
    }
}
