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
        // Clamp paging: page 0 would produce a negative OFFSET (a 500), and pageSize is unbounded
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var totalCount = await context.ContactMessages.CountAsync(cancellationToken).ConfigureAwait(false);
        var unreadCount = await context.ContactMessages.CountAsync(x => !x.IsRead, cancellationToken).ConfigureAwait(false);

        var items = await context.ContactMessages
            .AsNoTracking()
            .OrderByDescending(x => x.Created)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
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

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);

        return new ContactMessagesResponse
        {
            Items = items,
            TotalCount = totalCount,
            UnreadCount = unreadCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = totalPages,
            HasNextPage = page < totalPages,
            HasPreviousPage = page > 1
        };
    }
}