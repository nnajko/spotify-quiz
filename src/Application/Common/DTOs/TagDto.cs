namespace Application.Common.DTOs;

public sealed record TagDto
{
    public required Guid Id { get; init; }
    public required string Slug { get; init; }
    public required string Name { get; init; }
    public required bool IsActive { get; init; }
}
