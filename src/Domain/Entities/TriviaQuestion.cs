using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// A multiple-choice question in a trivia quiz (<see cref="Enums.QuizKind.Trivia"/>): one correct
/// answer and three wrong ones. Players see the four in a shuffled order.
/// </summary>
public class TriviaQuestion : BaseAuditableEntity
{
    public const int TextMaxLength = 500;
    public const int AnswerMaxLength = 200;
    public const int WrongAnswerCount = 3;

    public Guid SectionId { get; init; }

    public Section? Section { get; init; }

    public required string Text { get; set; }

    public required string CorrectAnswer { get; set; }

    public required string WrongAnswer1 { get; set; }

    public required string WrongAnswer2 { get; set; }

    public required string WrongAnswer3 { get; set; }

    /// <summary>Position within the section. Lower comes first.</summary>
    public int Order { get; set; }

    public IReadOnlyList<string> WrongAnswers => [WrongAnswer1, WrongAnswer2, WrongAnswer3];
}
