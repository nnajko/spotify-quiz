namespace Api.Contracts.Quizzes;

public class GenerateQuizRequest
{
    public List<Guid> SongIds { get; set; }
}