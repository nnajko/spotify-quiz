using System.Collections.ObjectModel;

using Domain.Common;

namespace Domain.Entities;

public class Section : BaseAuditableEntity
{
    public required string Title { get; init; }
    public required string Description { get; init; }

    /// <summary>Position within the parent quiz. Lower comes first.</summary>
    public int Order { get; set; }

    public Collection<Question> Questions { get; init; } = [];

    /// <summary>Multiple-choice questions, only used in trivia quizzes (music quizzes use <see cref="Questions"/>).</summary>
    public Collection<TriviaQuestion> TriviaQuestions { get; init; } = [];
    public Collection<Quiz> Quizzes { get; init; } = [];
}