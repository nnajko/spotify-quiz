namespace Api.Contracts.Questions;

internal sealed class QuestionResponse
{
    public required Guid Id { get; init; }
    public required Guid SongId { get; init; }
    public required string Question { get; init; }
    public required string Answer { get; init; }
}