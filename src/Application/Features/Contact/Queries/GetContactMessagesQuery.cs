using System.Diagnostics.CodeAnalysis;

using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;

namespace Application.Features.Contact.Queries;

public sealed record GetContactMessagesQuery : IQuery<ContactMessagesResponse>
{
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;

    /// <summary>true = unread only, false = read only, null = all.</summary>
    public bool? Unread { get; init; }

    /// <summary>Matches the sender's email or the message text.</summary>
    public string? Search { get; init; }

    /// <summary>Only contact form messages or only feedback; null = both.</summary>
    public ContactMessageKind? Kind { get; init; }
}

internal sealed class GetContactMessagesQueryHandler(
    IApplicationDbContext context
) : IQueryHandler<GetContactMessagesQuery, ContactMessagesResponse>
{
    [SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Search terms are lower-cased to match the SQL lower() comparison")]
    public async Task<Result<ContactMessagesResponse>> Handle(
        GetContactMessagesQuery query,
        CancellationToken cancellationToken = default)
    {
        // Clamp paging: page 0 would produce a negative OFFSET (a 500), and pageSize is unbounded
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var messages = context.ContactMessages.AsNoTracking();
        if (query.Unread is { } unread)
        {
            messages = messages.Where(x => x.IsRead != unread);
        }

        if (query.Kind is { } kind)
        {
            messages = messages.Where(x => x.Kind == kind);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = $"%{query.Search.Trim().ToLowerInvariant()}%";
                // ToLower(), not ToLowerInvariant(): Npgsql can't translate the invariant variant
#pragma warning disable CA1304, CA1311 // EF translates ToLower() to SQL lower()
            messages = messages.Where(x =>
                EF.Functions.Like(x.Email.ToLower(), pattern) ||
                EF.Functions.Like(x.Message.ToLower(), pattern));
#pragma warning restore CA1304, CA1311
        }

        var totalCount = await messages.CountAsync(cancellationToken).ConfigureAwait(false);

        // Always the overall unread count (for the badge), regardless of the filters
        var unreadCount = await context.ContactMessages.CountAsync(x => !x.IsRead, cancellationToken).ConfigureAwait(false);

        var items = await messages
            .OrderByDescending(x => x.Created)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new ContactMessageDto
            {
                Id = x.Id,
                Email = x.Email,
                Message = x.Message,
                Kind = x.Kind == ContactMessageKind.Feedback ? "Feedback" : "Contact",
                Rating = x.Rating,
                PagePath = x.PagePath,
                DeviceKind = x.DeviceKind,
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