namespace Application.Common.DTOs;

public sealed record ContactMessageDto
{
    public required Guid Id { get; init; }
    public required string Email { get; init; }
    public required string Message { get; init; }
    public string? ClientIp { get; init; }
    public required bool IsRead { get; init; }
    public DateTimeOffset? ReadAt { get; init; }
    public required DateTimeOffset Created { get; init; }
}
