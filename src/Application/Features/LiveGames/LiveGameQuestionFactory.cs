using Application.Common.DTOs;
using Application.Common.MultipleChoice;

using Domain.Enums;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.LiveGames;

/// <summary>
/// Turns a quiz into game questions for a play mode: classic (typed artist + AI question), party
/// (which song / which artist, four options, built from the party's own songs) or trivia
/// (the quiz's multiple-choice questions). Used by live games and by solo party play.
/// </summary>
public static class LiveGameQuestionFactory
{
    /// <summary>Fewest playable party questions for an existing quiz to be played in party mode.</summary>
    public const int MinPartyQuestions = 5;

    /// <summary>
    /// The mode a quiz is played in, decided by the quiz itself: trivia quizzes are trivia, parties
    /// (party-only quizzes) are party, and every other music quiz is classic.
    /// </summary>
    public static LiveGameMode ResolveMode(QuizDto quiz)
    {
        ArgumentNullException.ThrowIfNull(quiz);
        if (quiz.Kind == nameof(QuizKind.Trivia))
        {
            return LiveGameMode.Trivia;
        }

        return quiz.IsPartyOnly ? LiveGameMode.Party : LiveGameMode.Classic;
    }

    public static Result<IReadOnlyList<LiveGameQuestion>> Build(QuizDto quiz, LiveGameMode mode)
    {
        ArgumentNullException.ThrowIfNull(quiz);

        // Empty sections don't count as rounds, so the double-points final is always a real round.
        var sections = quiz.Sections.Where(s => s.Questions.Count > 0).ToList();
        List<LiveGameQuestion> questions = mode switch
        {
            LiveGameMode.Trivia => BuildTrivia(sections),
            LiveGameMode.Party => BuildParty(sections),
            _ => BuildClassic(sections)
        };

        if (questions.Count == 0)
        {
            return Result.Failure<IReadOnlyList<LiveGameQuestion>>(
                mode == LiveGameMode.Party ? LiveGameErrors.NotEnoughSongsForParty : LiveGameErrors.NoQuestions);
        }

        if (mode == LiveGameMode.Party && questions.Count < MinPartyQuestions)
        {
            return Result.Failure<IReadOnlyList<LiveGameQuestion>>(LiveGameErrors.NotEnoughSongsForParty);
        }

        return Result.Success<IReadOnlyList<LiveGameQuestion>>(questions);
    }

    private static List<LiveGameQuestion> BuildClassic(List<SectionDto> sections) =>
        [.. sections.SelectMany((section, sectionIndex) => section.Questions.Select(q => new LiveGameQuestion(
            q.Id,
            section.Title,
            q.Question,
            q.Answer,
            q.Song?.Artist,
            q.Song?.Title,
            sectionIndex,
            q.Song?.YearVerified == true ? q.Song.Year : null,
            PreviewUrl: q.Song?.PreviewUrl)))];

    private static List<LiveGameQuestion> BuildTrivia(List<SectionDto> sections) =>
        [.. sections.SelectMany((section, sectionIndex) => section.Questions
            .Where(q => q.WrongAnswers is { Count: MultipleChoiceRules.WrongOptionCount })
            .Select(q => new LiveGameQuestion(
                q.Id,
                section.Title,
                q.Question,
                q.Answer,
                null,
                null,
                sectionIndex,
                null,
                MultipleChoiceRules.Arrange(q.Id, q.Answer, q.WrongAnswers!))))];

    /// <summary>
    /// Every song in the quiz is a possible wrong option, but only songs with a preview clip become
    /// questions (party mode is all about hearing the song).
    /// </summary>
    private static List<LiveGameQuestion> BuildParty(List<SectionDto> sections)
    {
        var rows = sections
            .SelectMany((section, sectionIndex) => section.Questions
                .Where(q => q.Song is not null)
                .Select(q => (Section: section, SectionIndex: sectionIndex, Question: q, Song: q.Song!)))
            .ToList();

        var built = PartyQuestionBuilder
            .Build([.. rows.Select(r => new PartySong(r.Question.Id, r.Song.Title, r.Song.Artist, r.Song.YearVerified ? r.Song.Year : null, r.Song.Isrc))])
            .ToDictionary(q => q.QuestionId);

        return [.. rows
            .Where(r => !string.IsNullOrEmpty(r.Song.PreviewUrl) && built.ContainsKey(r.Question.Id))
            .Select(r =>
            {
                var party = built[r.Question.Id];
                return new LiveGameQuestion(
                    r.Question.Id,
                    r.Section.Title,
                    string.Empty,
                    party.Choice.CorrectOption,
                    r.Song.Artist,
                    r.Song.Title,
                    r.SectionIndex,
                    null,
                    party.Choice,
                    party.Prompt,
                    r.Song.PreviewUrl);
            })];
    }
}
