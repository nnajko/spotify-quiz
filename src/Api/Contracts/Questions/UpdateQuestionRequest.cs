namespace Api.Contracts.Questions;

public sealed class UpdateQuestionRequest
{
    public required string Question { get; init; }
    public required string Answer { get; init; }
}
