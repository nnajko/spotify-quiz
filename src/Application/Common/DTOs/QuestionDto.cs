namespace Application.Common.DTOs;

public sealed record QuestionDto
{
    public required Guid Id { get; init; }
    public required Guid SongId { get; init; }
    public required string Question { get; init; }
    public required string Answer { get; init; }
    public SongDto? Song { get; init; }
}