namespace Application.Common.DTOs;

public sealed record ContactMessagesResponse
{
    public required IReadOnlyList<ContactMessageDto> Items { get; init; }
    public required int TotalCount { get; init; }
    public required int UnreadCount { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalPages { get; init; }
    public required bool HasNextPage { get; init; }
    public required bool HasPreviousPage { get; init; }
}
