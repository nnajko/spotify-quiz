namespace Application.Common.DTOs;

public sealed record SongDto
{
    public required Guid Id { get; init; }
    public required string Identifier { get; init; }
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required string Album { get; init; }
    public required int Year { get; init; }
    public string? PreviewUrl { get; init; }
}