namespace Application.Common.Models;

public class JobInstance
{
    public required string Identifier { get; init; }

    /// <summary>The id the quiz will get once generated, when the job creates a quiz.</summary>
    public Guid? QuizId { get; init; }
}
