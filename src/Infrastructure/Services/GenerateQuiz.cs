using System.Collections.ObjectModel;

using Application.Common.Interfaces;

using Domain.Common;
using Domain.Entities;

using Microsoft.Extensions.Logging;

using SharedKernel;

namespace Infrastructure.Services;

internal sealed partial class GenerateQuiz(
    IAiService aiService,
    IImageSearchService imageSearchService,
    ILogger<GenerateQuiz> logger
)
{
    public async Task<Result<Quiz>> GenerateQuizWithIdAsync(Guid id, Song[] songs, Guid? ownerId)
    {
        var quizInformationResult = await aiService.GetQuizInformationAsync(songs).ConfigureAwait(false);
        if (quizInformationResult.IsFailure)
        {
            return Result.Failure<Quiz>(new ApplicationError("GenerateQuizWithId.Null", "Null result from generation."));
        }

        // Validate that all songs are used in the generated quiz. The AI occasionally returns
        // non-Guid strings as question IDs (hallucinated, truncated, or formatted oddly); treat
        // those the same as missing songs rather than crashing the job.
        var inputSongIds = songs.Select(s => s.Id).ToHashSet();
        var usedSongIds = quizInformationResult.Value.Sections
            .SelectMany(s => s.Questions)
            .Select(q => Guid.TryParse(q.Id, out var guid) ? (Guid?)guid : null)
            .Where(g => g is not null)
            .Select(g => g!.Value)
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

        // Search for a cover image using AI-generated keywords (fall back to title)
        var imageSearchKeywords = quizInformationResult.Value.ImageSearchKeywords;
        var imageQuery = !string.IsNullOrWhiteSpace(imageSearchKeywords)
            ? imageSearchKeywords
            : quizInformationResult.Value.Title;

        string? coverImageUrl = null;
        string? coverImageThumbUrl = null;
        string? coverImageAuthor = null;
        string? coverImageAuthorUrl = null;

        var coverImageResult = await imageSearchService
            .SearchCoverImageAsync(imageQuery)
            .ConfigureAwait(false);

        if (coverImageResult is not null)
        {
            coverImageUrl = coverImageResult.Url;
            coverImageThumbUrl = coverImageResult.ThumbUrl;
            coverImageAuthor = coverImageResult.Author;
            coverImageAuthorUrl = coverImageResult.AuthorUrl;
            LogCoverImageFound(logger, imageQuery, coverImageResult.Author);
        }
        else
        {
            LogCoverImageNotFound(logger, imageQuery);
        }

        return new Quiz
        {
            Id = id,
            Title = quizInformationResult.Value.Title,
            Description = quizInformationResult.Value.Description,
            DecisiveQuestion = quizInformationResult.Value.DecisiveQuestion,
            DecisiveAnswer = quizInformationResult.Value.DecisiveAnswer,
            OwnerId = ownerId,
            CoverImageUrl = coverImageUrl,
            CoverImageThumbUrl = coverImageThumbUrl,
            CoverImageAuthor = coverImageAuthor,
            CoverImageAuthorUrl = coverImageAuthorUrl,
            CoverImageSearchKeywords = imageSearchKeywords,
            // Note: PublicationStatus defaults to Draft (private) via entity default
            Sections = new Collection<Section>([.. quizInformationResult.Value.Sections.Select((section, sectionIndex) => new Section
            {
                Title = section.Title,
                Description = section.Description,
                Order = sectionIndex,
                Questions = new Collection<Question>([.. section.Questions
                    .Where(q => Guid.TryParse(q.Id, out _))
                    .Select((question, questionIndex) => new Question
                {
                    SongId = Guid.Parse(question.Id),
                    SongQuestion = question.Question,
                    SongAnswer = question.Answer,
                    Order = questionIndex
                })])
            })])
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Cover image found for quiz '{quizTitle}' by photographer {photographer}")]
    private static partial void LogCoverImageFound(ILogger logger, string quizTitle, string photographer);

    [LoggerMessage(Level = LogLevel.Information, Message = "No cover image found for quiz '{quizTitle}'")]
    private static partial void LogCoverImageNotFound(ILogger logger, string quizTitle);
}