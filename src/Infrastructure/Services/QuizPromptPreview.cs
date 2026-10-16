using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Entities;
using Domain.Enums;

namespace Infrastructure.Services;

internal sealed class QuizPromptPreview : IQuizPromptPreview
{
    // Placeholder songs: the real list is only known once the playlist is read.
    private static readonly Song[] SampleSongs =
    [
        new() { Identifier = "sample", Title = "(låt från spellistan)", Artist = "(artist)", Album = "(album)", Year = 1985 },
        new() { Identifier = "sample", Title = "(låt från spellistan)", Artist = "(artist)", Album = "(album)", Year = 1999 },
        new() { Identifier = "sample", Title = "(låt från spellistan)", Artist = "(artist)", Album = "(album)", Year = 2012 }
    ];

    public string BuildQuizPrompt(QuizStyle style, QuizPromptExtras extras) =>
        QuizPrompts.BuildQuizPrompt(SampleSongs, style, QuizPrompts.DecisiveCategories[0], extras);

    public string BuildTriviaPrompt(string topic, QuizStyle style, QuizPromptExtras extras) =>
        QuizPrompts.BuildTriviaPrompt(topic, SharedKernel.QuizSongLimits.MediumLength, style, QuizPrompts.DecisiveCategories[0], extras);
}
