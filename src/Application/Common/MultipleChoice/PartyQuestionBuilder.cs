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
/// options from the same era), otherwise null; <paramref name="Isrc"/> (country code SE) helps tell
/// Swedish artists apart.
/// </summary>
public sealed record PartySong(Guid QuestionId, string Title, string Artist, int? Year = null, string? Isrc = null);

/// <summary>One party-mode question: which song or artist is playing, out of four.</summary>
public sealed record PartyQuestion(Guid QuestionId, PartyPrompt Prompt, MultipleChoiceQuestion Choice);

/// <summary>
/// Builds party-mode questions without AI: the wrong options are other songs (or artists) from the
/// same quiz, preferring the same language (a lone Swedish title among English ones gives the answer
/// away, see <see cref="SongLanguage"/>), then the same era (same decade, then within ten years) so
/// they stay plausible even when the songs come from the whole library. Questions alternate between
/// "which song" and "which artist"; when a question can't get three clearly different wrong options
/// for one prompt – or would leave the right answer as the only one of its language – it tries the
/// other, and is skipped if neither works.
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
            var first = TryBuild(songs[i], preferred, songs);
            var question = first is { GivesAway: false }
                ? first
                : TryBuild(songs[i], other, songs) is { GivesAway: false } alternative ? alternative : first ?? TryBuild(songs[i], other, songs);
            if (question is not null)
            {
                questions.Add(question.Question);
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

    /// <summary>Whether a song counts as Swedish for a prompt (title language, or artist).</summary>
    internal static bool IsSwedish(PartySong song, PartyPrompt prompt) =>
        prompt == PartyPrompt.Title
            ? SongLanguage.IsSwedishTitle(DisplayText(song, prompt))
            : SongLanguage.IsSwedishArtist(DisplayText(song, prompt), song.Isrc);

    /// <summary>A built question, and whether its right answer is the only option of its language.</summary>
    internal sealed record Built(PartyQuestion Question, bool GivesAway);

    internal static Built? TryBuild(PartySong song, PartyPrompt prompt, IReadOnlyList<PartySong> pool)
    {
        var correct = DisplayText(song, prompt);
        if (string.IsNullOrWhiteSpace(correct))
        {
            return null;
        }

        var swedish = IsSwedish(song, prompt);

        // Candidates: other songs whose text is clearly different from the correct one and from
        // each other (no "Dancing Queen" next to "Dancing Queen - Live", no same artist twice),
        // closest era first. The pick is deterministic per question so a rebuilt game shows the
        // same options.
        var chosen = new List<(string Text, bool Swedish)>(MultipleChoiceRules.WrongOptionCount);
        var candidates = pool
            .Where(other => other.QuestionId != song.QuestionId)
            .Select(other => (Text: DisplayText(other, prompt), Swedish: IsSwedish(other, prompt), Era: EraDistance(song.Year, other.Year)))
            .Where(c => !string.IsNullOrWhiteSpace(c.Text))
            .OrderBy(c => c.Swedish == swedish ? 0 : 1)
            .ThenBy(c => c.Era)
            .ThenBy(c => StableHash.Of(song.QuestionId, c.Text))
            .ThenBy(c => c.Text, StringComparer.Ordinal);

        foreach (var candidate in candidates)
        {
            if (IsSameOrNearlySame(candidate.Text, correct) || chosen.Any(c => IsSameOrNearlySame(c.Text, candidate.Text)))
            {
                continue;
            }

            chosen.Add((candidate.Text, candidate.Swedish));
            if (chosen.Count == MultipleChoiceRules.WrongOptionCount)
            {
                // Same-language options come first, so this only happens when the pool has no
                // other option of the right answer's language.
                var givesAway = chosen.All(c => c.Swedish != swedish);
                var choice = MultipleChoiceRules.Arrange(song.QuestionId, correct, [.. chosen.Select(c => c.Text)]);
                return new Built(new PartyQuestion(song.QuestionId, prompt, choice), givesAway);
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
