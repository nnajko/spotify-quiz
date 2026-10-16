using Application.Common.Previews;
using Application.Common.Scoring;

namespace Application.Common.MultipleChoice;

/// <summary>What a party-mode question asks for.</summary>
public enum PartyPrompt
{
    /// <summary>"Vilken låt?" – the options are song titles.</summary>
    Title = 0,

    /// <summary>"Vilken artist?" – the options are artists.</summary>
    Artist = 1
}

/// <summary>
/// A song in a party round. <paramref name="QuestionId"/> keys the question and its option order;
/// <paramref name="Year"/> is the original release year when it's reliable (used to pick wrong
/// options from the same era), otherwise null.
/// </summary>
public sealed record PartySong(Guid QuestionId, string Title, string Artist, int? Year = null);

/// <summary>One party-mode question: which song or artist is playing, out of four.</summary>
public sealed record PartyQuestion(Guid QuestionId, PartyPrompt Prompt, MultipleChoiceQuestion Choice);

/// <summary>
/// Builds party-mode questions without AI: the wrong options are other songs (or artists) from the
/// same quiz, preferring songs from the same era (same decade, then within ten years) so they stay
/// plausible even when the songs come from the whole library. Questions alternate
/// between "which song" and "which artist"; when a question can't get three clearly different
/// wrong options for one prompt it tries the other, and is skipped if neither works.
/// </summary>
public static class PartyQuestionBuilder
{
    /// <summary>Fewest songs a party needs: enough for distinct wrong options and a real game.</summary>
    public const int MinSongs = 8;

    public static IReadOnlyList<PartyQuestion> Build(IReadOnlyList<PartySong> songs)
    {
        ArgumentNullException.ThrowIfNull(songs);

        var questions = new List<PartyQuestion>(songs.Count);
        for (var i = 0; i < songs.Count; i++)
        {
            var preferred = i % 2 == 0 ? PartyPrompt.Title : PartyPrompt.Artist;
            var other = preferred == PartyPrompt.Title ? PartyPrompt.Artist : PartyPrompt.Title;
            var question = TryBuild(songs[i], preferred, songs) ?? TryBuild(songs[i], other, songs);
            if (question is not null)
            {
                questions.Add(question);
            }
        }

        return questions;
    }

    /// <summary>The text shown for a song under a prompt: the cleaned title or the primary artist.</summary>
    public static string DisplayText(PartySong song, PartyPrompt prompt)
    {
        ArgumentNullException.ThrowIfNull(song);
        return prompt == PartyPrompt.Title
            ? PreviewSearchText.CleanTitle(song.Title)
            : PreviewSearchText.PrimaryArtist(song.Artist);
    }

    internal static PartyQuestion? TryBuild(PartySong song, PartyPrompt prompt, IReadOnlyList<PartySong> pool)
    {
        var correct = DisplayText(song, prompt);
        if (string.IsNullOrWhiteSpace(correct))
        {
            return null;
        }

        // Candidates: other songs whose text is clearly different from the correct one and from
        // each other (no "Dancing Queen" next to "Dancing Queen - Live", no same artist twice),
        // closest era first. The pick is deterministic per question so a rebuilt game shows the
        // same options.
        var chosen = new List<string>(MultipleChoiceRules.WrongOptionCount);
        var candidates = pool
            .Where(other => other.QuestionId != song.QuestionId)
            .Select(other => (Text: DisplayText(other, prompt), Era: EraDistance(song.Year, other.Year)))
            .Where(c => !string.IsNullOrWhiteSpace(c.Text))
            .OrderBy(c => c.Era)
            .ThenBy(c => StableHash.Of(song.QuestionId, c.Text))
            .ThenBy(c => c.Text, StringComparer.Ordinal)
            .Select(c => c.Text);

        foreach (var text in candidates)
        {
            if (IsSameOrNearlySame(text, correct) || chosen.Any(c => IsSameOrNearlySame(c, text)))
            {
                continue;
            }

            chosen.Add(text);
            if (chosen.Count == MultipleChoiceRules.WrongOptionCount)
            {
                return new PartyQuestion(song.QuestionId, prompt, MultipleChoiceRules.Arrange(song.QuestionId, correct, chosen));
            }
        }

        return null;
    }

    /// <summary>
    /// 0 for the same decade, 1 within ten years, 2 otherwise. Without a reliable year on either
    /// song every candidate counts as the same era, so the order falls back to the stable hash.
    /// </summary>
    internal static int EraDistance(int? year, int? otherYear)
    {
        if (year is not { } a || otherYear is not { } b)
        {
            return year is null ? 0 : 2;
        }

        if (a / 10 == b / 10)
        {
            return 0;
        }

        return Math.Abs(a - b) <= 10 ? 1 : 2;
    }

    /// <summary>Equal after normalization, or close enough that a player could confuse them.</summary>
    internal static bool IsSameOrNearlySame(string a, string b)
    {
        var x = FuzzyMatcher.NormalizeName(a);
        var y = FuzzyMatcher.NormalizeName(b);
        return x == y || FuzzyMatcher.SimilarityPercentage(x, y) >= FuzzyMatcher.SimilarityThreshold;
    }
}
