namespace Application.Common.DTOs;

public sealed record QuestionDto
{
    public required Guid Id { get; init; }
    public required Guid SongId { get; init; }
    public required string Question { get; init; }
    public required string Answer { get; init; }
    public SongDto? Song { get; init; }

    /// <summary>
    /// Trivia only: the three wrong answers (<see cref="Answer"/> is the correct one). Null for
    /// music questions. Trivia questions have no song, so <see cref="SongId"/> is empty.
    /// </summary>
    public IReadOnlyList<string>? WrongAnswers { get; init; }

    /// <summary>Trivia only: all four answers in the fixed display order (A–D).</summary>
    public IReadOnlyList<string>? Options { get; init; }
}