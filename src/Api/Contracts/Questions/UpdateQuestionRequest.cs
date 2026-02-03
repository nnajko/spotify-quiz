namespace Api.Contracts.Questions;

internal sealed class UpdateQuestionRequest
{
    public required string Question { get; init; }
    public required string Answer { get; init; }
}
