using System.Collections.ObjectModel;

using Application.Common.Interfaces;

using Domain.Common;
using Domain.Entities;

using SharedKernel;

namespace Infrastructure.Services;

internal sealed class GenerateQuiz(
    IAiService aiService
)
{
    public async Task<Result<Quiz>> GenerateQuizWithIdAsync(Guid id, Song[] songs, Guid? ownerId)
    {
        var quizInformationResult = await aiService.GetQuizInformationAsync(songs).ConfigureAwait(false);
        if (quizInformationResult.IsFailure)
        {
            return Result.Failure<Quiz>(new ApplicationError("GenerateQuizWithId.Null", "Null result from generation."));
        }

        // Validate that all songs are used in the generated quiz
        var inputSongIds = songs.Select(s => s.Id).ToHashSet();
        var usedSongIds = quizInformationResult.Value.Sections
            .SelectMany(s => s.Questions)
            .Select(q => Guid.Parse(q.Id))
            .ToHashSet();

        var missingSongIds = inputSongIds.Except(usedSongIds).ToList();
        if (missingSongIds.Count > 0)
        {
            var missingSongTitles = songs
                .Where(s => missingSongIds.Contains(s.Id))
                .Select(s => $"'{s.Title}' by {s.Artist}")
                .ToList();

            return Result.Failure<Quiz>(new ApplicationError(
                "GenerateQuizWithId.MissingSongs",
                $"The AI did not include all songs. Missing: {string.Join(", ", missingSongTitles)}"));
        }

        return new Quiz
        {
            Id = id,
            Title = quizInformationResult.Value.Title,
            Description = quizInformationResult.Value.Description,
            DecisiveQuestion = quizInformationResult.Value.DecisiveQuestion,
            DecisiveAnswer = quizInformationResult.Value.DecisiveAnswer,
            OwnerId = ownerId,
            // Note: PublicationStatus defaults to Draft (private) via entity default
            Sections = new Collection<Section>([.. quizInformationResult.Value.Sections.Select(section => new Section
            {
                Title = section.Title,
                Description = section.Description,
                Questions = new Collection<Question>([.. section.Questions.Select(question => new Question
                {
                    SongId = Guid.Parse(question.Id),
                    SongQuestion = question.Question,
                    SongAnswer = question.Answer
                })])
            })])
        };
    }
}