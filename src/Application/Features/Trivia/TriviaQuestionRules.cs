using System.Text.RegularExpressions;

using Application.Common.Models;
using Application.Common.MultipleChoice;

using Domain.Entities;

namespace Application.Features.Trivia;

/// <summary>A trivia question that passed validation: text, the correct answer and three distinct wrong ones.</summary>
public sealed record ValidTriviaQuestion(string Text, string CorrectAnswer, IReadOnlyList<string> WrongAnswers);

/// <summary>
/// Checks AI-written trivia questions before they are saved: exactly one correct answer and three
/// distinct wrong answers, none of which equals the correct one (ignoring case and spacing),
/// within the length limits. Questions that don't pass are dropped rather than repaired.
/// </summary>
public static partial class TriviaQuestionRules
{
    public const int MinTextLength = 5;

    /// <summary>Fewest valid questions a generated trivia quiz may have.</summary>
    public const int MinQuestions = 5;

    public static ValidTriviaQuestion? Validate(TriviaQuestionInformation? question)
    {
        if (question is null)
        {
            return null;
        }

        return Validate(question.Question, question.CorrectAnswer, question.WrongAnswers);
    }

    public static ValidTriviaQuestion? Validate(string? text, string? correctAnswer, IReadOnlyList<string?>? wrongAnswers)
    {
        var cleanText = Clean(text);
        var correct = Clean(correctAnswer);
        if (cleanText.Length < MinTextLength || cleanText.Length > TriviaQuestion.TextMaxLength
            || correct.Length == 0 || correct.Length > TriviaQuestion.AnswerMaxLength)
        {
            return null;
        }

        var wrong = (wrongAnswers ?? []).Select(Clean).ToList();
        if (wrong.Count != MultipleChoiceRules.WrongOptionCount
            || wrong.Any(w => w.Length == 0 || w.Length > TriviaQuestion.AnswerMaxLength))
        {
            return null;
        }

        var keys = wrong.Select(Key).Append(Key(correct)).ToList();
        if (keys.Distinct(StringComparer.Ordinal).Count() != keys.Count)
        {
            return null;
        }

        return new ValidTriviaQuestion(cleanText, correct, wrong);
    }

    /// <summary>Trimmed, with runs of whitespace collapsed.</summary>
    internal static string Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : WhitespaceRegex().Replace(value, " ").Trim();

#pragma warning disable CA1308 // Lowercase only to compare answers, never shown
    internal static string Key(string value) => Clean(value).ToLowerInvariant();
#pragma warning restore CA1308

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
