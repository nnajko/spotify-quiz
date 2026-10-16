using System.Security.Cryptography;
using System.Text;

using Application.Features.Moderation.Text;

using Domain.Entities;

namespace Application.Features.Moderation;

/// <summary>
/// The text of a quiz as seen by moderation: every field a user can write in, plus the linked songs as context.
/// </summary>
internal sealed record ModerationContent(
    IReadOnlyList<ModerationField> Fields,
    IReadOnlyList<ModerationSong> Songs,
    string ContentHash)
{
    /// <summary>
    /// Builds the content from a quiz loaded with Sections → Questions, and the songs those questions link to.
    /// </summary>
    public static ModerationContent From(Quiz quiz, IReadOnlyDictionary<Guid, Song> songs)
    {
        var fields = new List<ModerationField>
        {
            new("title", quiz.Title),
            new("description", quiz.Description),
            new("decisiveQuestion", quiz.DecisiveQuestion),
            new("decisiveAnswer", quiz.DecisiveAnswer)
        };
        var linkedSongs = new List<ModerationSong>();

        var sections = quiz.Sections.OrderBy(s => s.Order).ThenBy(s => s.Created).ToList();
        for (var s = 0; s < sections.Count; s++)
        {
            var section = sections[s];
            fields.Add(new($"sections[{s + 1}].title", section.Title));
            fields.Add(new($"sections[{s + 1}].description", section.Description));

            var questions = section.Questions.OrderBy(q => q.Order).ThenBy(q => q.Created).ToList();
            for (var q = 0; q < questions.Count; q++)
            {
                var question = questions[q];
                var prefix = $"sections[{s + 1}].questions[{q + 1}]";
                fields.Add(new($"{prefix}.question", question.SongQuestion));
                fields.Add(new($"{prefix}.answer", question.SongAnswer));

                if (songs.TryGetValue(question.SongId, out var song))
                {
                    linkedSongs.Add(new ModerationSong(prefix, song.Artist, song.Title));
                }
            }

            var trivia = section.TriviaQuestions.OrderBy(q => q.Order).ThenBy(q => q.Created).ToList();
            for (var q = 0; q < trivia.Count; q++)
            {
                var question = trivia[q];
                var prefix = $"sections[{s + 1}].questions[{q + 1}]";
                fields.Add(new($"{prefix}.question", question.Text));
                fields.Add(new($"{prefix}.answer", question.CorrectAnswer));
                for (var w = 0; w < question.WrongAnswers.Count; w++)
                {
                    fields.Add(new($"{prefix}.wrongAnswers[{w + 1}]", question.WrongAnswers[w]));
                }
            }
        }

        return new ModerationContent(fields, linkedSongs, Hash(fields, quiz.CoverImageUrl));
    }

    public IEnumerable<string> SongMetadata => Songs.SelectMany(s => new[] { s.Artist, s.Title });

    private static string Hash(IEnumerable<ModerationField> fields, string? coverImageUrl)
    {
        var builder = new StringBuilder();
        foreach (var field in fields)
        {
            builder.Append(field.Name).Append('\u001f').Append(field.Text).Append('\u001e');
        }

        builder.Append("cover\u001f").Append(coverImageUrl);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }
}

/// <summary>
/// A song linked to a question, given to the AI as context (a swear word in a real song title is fine).
/// </summary>
internal sealed record ModerationSong(string Question, string Artist, string Title);
