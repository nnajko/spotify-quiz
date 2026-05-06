namespace Application.Common.DTOs;

public sealed record BannerDto
{
    public required Guid Id { get; init; }
    public required string Text { get; init; }
    public required bool IsActive { get; init; }
    public required DateTimeOffset Created { get; init; }
    public string? LinkUrl { get; init; }
    public string? LinkLabel { get; init; }
}
