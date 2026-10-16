using Application.Common.DTOs;

using Domain.Entities;

namespace Application.Common.MultipleChoice;

public static class TriviaQuestionMapping
{
    /// <summary>
    /// Maps a trivia question into the shared question shape: <see cref="QuestionDto.Answer"/> is
    /// the correct answer and <see cref="QuestionDto.Options"/> the four answers in display order.
    /// </summary>
    public static QuestionDto ToDto(TriviaQuestion question)
    {
        ArgumentNullException.ThrowIfNull(question);

        var arranged = Arrange(question);
        return new QuestionDto
        {
            Id = question.Id,
            SongId = Guid.Empty,
            Question = question.Text,
            Answer = question.CorrectAnswer,
            WrongAnswers = question.WrongAnswers,
            Options = arranged.Options
        };
    }

    public static MultipleChoiceQuestion Arrange(TriviaQuestion question)
    {
        ArgumentNullException.ThrowIfNull(question);
        return MultipleChoiceRules.Arrange(question.Id, question.CorrectAnswer, question.WrongAnswers);
    }
}
