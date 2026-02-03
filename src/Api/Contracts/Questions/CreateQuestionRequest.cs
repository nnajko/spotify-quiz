namespace Api.Contracts.Questions;

internal sealed class CreateQuestionRequest
{
    public required Guid SongId { get; init; } 
    public required string Question { get; init; }
    public required string Answer { get; init; }
}