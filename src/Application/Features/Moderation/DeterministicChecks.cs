using Domain.Entities;

using SharedKernel;

namespace Application.Features.Moderation;

/// <summary>
/// Structural checks that don't need AI: the quiz must be complete before it can be published.
/// </summary>
internal static class DeterministicChecks
{
    public const string NoSections = "NoSections";
    public const string EmptySection = "EmptySection";
    public const string TooFewQuestions = "TooFewQuestions";
    public const string MissingQuestionText = "MissingQuestionText";
    public const string MissingAnswer = "MissingAnswer";
    public const string MissingTitle = "MissingTitle";
    public const string UntrustedCoverImage = "UntrustedCoverImage";

    /// <summary>
    /// Hosts that quiz cover images may come from (the same hosts the OG image endpoint allows).
    /// </summary>
    public static readonly IReadOnlySet<string> AllowedImageHosts =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "images.unsplash.com", "plus.unsplash.com", "i.scdn.co" };

    public static IReadOnlyList<string> Run(Quiz quiz)
    {
        var issues = new List<string>();

        if (string.IsNullOrWhiteSpace(quiz.Title))
        {
            issues.Add(MissingTitle);
        }

        if (quiz.Sections.Count == 0)
        {
            issues.Add(NoSections);
        }

        if (quiz.Sections.Any(s => s.Questions.Count == 0))
        {
            issues.Add(EmptySection);
        }

        var questions = quiz.Sections.SelectMany(s => s.Questions).ToList();
        if (quiz.Sections.Count > 0 && questions.Count < QuizSongLimits.Min)
        {
            issues.Add(TooFewQuestions);
        }

        if (questions.Any(q => string.IsNullOrWhiteSpace(q.SongQuestion)))
        {
            issues.Add(MissingQuestionText);
        }

        if (questions.Any(q => string.IsNullOrWhiteSpace(q.SongAnswer)))
        {
            issues.Add(MissingAnswer);
        }

        if (!string.IsNullOrEmpty(quiz.CoverImageUrl) && !IsTrustedImage(quiz.CoverImageUrl))
        {
            issues.Add(UntrustedCoverImage);
        }

        return issues;
    }

    /// <summary>
    /// Owner-facing explanation of the structural issues, in Swedish or English.
    /// </summary>
    public static string Describe(IReadOnlyList<string> issues, string language)
    {
        var swedish = !string.Equals(language, "en", StringComparison.OrdinalIgnoreCase);
        var lines = issues.Select(issue => (issue, swedish) switch
        {
            (NoSections, true) => "Quizet har inga avsnitt.",
            (NoSections, false) => "The quiz has no sections.",
            (EmptySection, true) => "Minst ett avsnitt saknar frågor.",
            (EmptySection, false) => "At least one section has no questions.",
            (TooFewQuestions, true) => $"Quizet behöver minst {QuizSongLimits.Min} frågor.",
            (TooFewQuestions, false) => $"The quiz needs at least {QuizSongLimits.Min} questions.",
            (MissingQuestionText, true) => "Minst en fråga saknar frågetext.",
            (MissingQuestionText, false) => "At least one question has no question text.",
            (MissingAnswer, true) => "Minst en fråga saknar svar.",
            (MissingAnswer, false) => "At least one question has no answer.",
            (MissingTitle, true) => "Quizet saknar titel.",
            (MissingTitle, false) => "The quiz has no title.",
            (UntrustedCoverImage, true) => "Omslagsbilden kommer från en okänd källa. Välj en ny omslagsbild.",
            (UntrustedCoverImage, false) => "The cover image comes from an unknown source. Please pick a new cover image.",
            _ => issue
        });

        return string.Join(" ", lines);
    }

    private static bool IsTrustedImage(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && AllowedImageHosts.Contains(uri.Host);
}
