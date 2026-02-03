namespace Api.Contracts.Quizzes;

internal sealed class GenerateQuizRequest
{
    public required IReadOnlyList<Guid> SongIds { get; init; }
}