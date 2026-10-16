using System.Collections.ObjectModel;

using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Trivia;

using Domain.Common;
using Domain.Entities;
using Domain.Enums;

using Microsoft.Extensions.Logging;

using SharedKernel;
using SharedKernel.Errors;

namespace Infrastructure.Services;

internal sealed partial class GenerateQuiz(
    IAiService aiService,
    IImageSearchService imageSearchService,
    ILogger<GenerateQuiz> logger
)
{
    public async Task<Result<Quiz>> GenerateQuizWithIdAsync(Guid id, Song[] songs, Guid? ownerId, QuizRound[]? rounds = null, QuizStyle style = QuizStyle.Classic, string? sourcePlaylistIds = null, QuizGenerationExtras? extras = null)
    {
        var theme = SeasonCatalog.Find(extras?.Theme)?.Slug;
        var guidance = QuizPrompts.SanitizeGuidance(extras?.PromptGuidance);
        var promptExtras = theme is null && guidance is null ? null : new QuizPromptExtras(theme, guidance);

        var quizInformationResult = await aiService.GetQuizInformationAsync(songs, style, promptExtras).ConfigureAwait(false);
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

        // Multi-playlist quizzes keep the AI's questions but use one section per playlist.
        var sections = rounds is { Length: > 1 }
            ? GroupIntoRounds(quizInformationResult.Value.Sections, rounds)
            : quizInformationResult.Value.Sections;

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
            Style = style,
            SourcePlaylistIds = sourcePlaylistIds,
            Theme = theme,
            GenerationGuidance = guidance,
            CoverImageUrl = coverImageUrl,
            CoverImageThumbUrl = coverImageThumbUrl,
            CoverImageAuthor = coverImageAuthor,
            CoverImageAuthorUrl = coverImageAuthorUrl,
            CoverImageSearchKeywords = imageSearchKeywords,
            // Note: PublicationStatus defaults to Draft (private) via entity default
            Sections = new Collection<Section>([.. sections.Select((section, sectionIndex) => new Section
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

    /// <summary>
    /// Generates a trivia quiz on a topic. Questions that fail <see cref="TriviaQuestionRules"/>
    /// (not exactly one correct and three distinct wrong answers) are dropped; empty sections too.
    /// </summary>
    public async Task<Result<Quiz>> GenerateTriviaQuizWithIdAsync(Guid id, string topic, int questionCount, Guid? ownerId, QuizStyle style = QuizStyle.Classic, QuizGenerationExtras? extras = null)
    {
        var theme = SeasonCatalog.Find(extras?.Theme)?.Slug;
        var guidance = QuizPrompts.SanitizeGuidance(extras?.PromptGuidance);
        var promptExtras = theme is null && guidance is null ? null : new QuizPromptExtras(theme, guidance);
        var cleanTopic = QuizPrompts.SanitizeTopic(topic);

        var generated = await aiService.GetTriviaQuizAsync(cleanTopic, questionCount, style, promptExtras).ConfigureAwait(false);
        if (generated.IsFailure)
        {
            return Result.Failure<Quiz>(generated.ApplicationError);
        }

        var info = generated.Value;
        var sections = (info.Sections ?? [])
            .Select(section => new
            {
                section.Title,
                section.Description,
                Questions = (section.Questions ?? []).Select(TriviaQuestionRules.Validate).Where(q => q is not null).Select(q => q!).ToList()
            })
            .Where(section => section.Questions.Count > 0)
            .ToList();

        // The AI may write a few more than asked; never keep more than the chosen length.
        var kept = 0;
        var trimmed = sections
            .Select(section =>
            {
                var take = Math.Max(0, Math.Min(section.Questions.Count, questionCount - kept));
                kept += take;
                return section with { Questions = section.Questions.Take(take).ToList() };
            })
            .Where(section => section.Questions.Count > 0)
            .ToList();

        var total = trimmed.Sum(s => s.Questions.Count);
        if (total < TriviaQuestionRules.MinQuestions)
        {
            LogTooFewTriviaQuestions(logger, id, total);
            return Result.Failure<Quiz>(TriviaErrors.TooFewValidQuestions);
        }

        var imageQuery = !string.IsNullOrWhiteSpace(info.ImageSearchKeywords) ? info.ImageSearchKeywords : info.Title;
        var cover = await imageSearchService.SearchCoverImageAsync(imageQuery).ConfigureAwait(false);

        return new Quiz
        {
            Id = id,
            Title = Truncate(info.Title, 100),
            Description = Truncate(info.Description, 400),
            DecisiveQuestion = Truncate(info.DecisiveQuestion, 200),
            DecisiveAnswer = Truncate(info.DecisiveAnswer, 100),
            OwnerId = ownerId,
            Style = style,
            Kind = QuizKind.Trivia,
            Topic = cleanTopic,
            Theme = theme,
            GenerationGuidance = guidance,
            CoverImageUrl = cover?.Url,
            CoverImageThumbUrl = cover?.ThumbUrl,
            CoverImageAuthor = cover?.Author,
            CoverImageAuthorUrl = cover?.AuthorUrl,
            CoverImageSearchKeywords = info.ImageSearchKeywords,
            Sections = new Collection<Section>([.. trimmed.Select((section, sectionIndex) => new Section
            {
                Title = Truncate(section.Title, 200),
                Description = Truncate(section.Description, 400),
                Order = sectionIndex,
                TriviaQuestions = new Collection<TriviaQuestion>([.. section.Questions.Select((q, questionIndex) => new TriviaQuestion
                {
                    Text = q.Text,
                    CorrectAnswer = q.CorrectAnswer,
                    WrongAnswer1 = q.WrongAnswers[0],
                    WrongAnswer2 = q.WrongAnswers[1],
                    WrongAnswer3 = q.WrongAnswers[2],
                    Order = questionIndex
                })])
            })])
        };
    }

    private static string Truncate(string? value, int maxLength)
    {
        var text = value?.Trim() ?? string.Empty;
        return text.Length <= maxLength ? text : text[..maxLength];
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trivia quiz {quizId}: only {count} valid questions after validation")]
    private static partial void LogTooFewTriviaQuestions(ILogger logger, Guid quizId, int count);

    /// <summary>
    /// Regroups generated questions into the given rounds (in round order, songs in round order),
    /// titled after each round. Questions whose song isn't in any round are dropped, and rounds
    /// that end up empty are skipped. Descriptions are left empty since the AI wrote its section
    /// descriptions for its own grouping.
    /// </summary>
    internal static IReadOnlyList<SectionInformation> GroupIntoRounds(
        IReadOnlyList<SectionInformation> generated,
        IReadOnlyList<QuizRound> rounds)
    {
        var questionsBySong = new Dictionary<Guid, QuestionInformation>();
        foreach (var question in generated.SelectMany(s => s.Questions))
        {
            if (Guid.TryParse(question.Id, out var songId))
            {
                questionsBySong.TryAdd(songId, question);
            }
        }

        return [.. rounds
            .Select(round => new SectionInformation
            {
                Title = round.Title,
                Description = string.Empty,
                Questions = [.. round.SongIds
                    .Where(questionsBySong.ContainsKey)
                    .Select(songId => questionsBySong[songId])]
            })
            .Where(section => section.Questions.Count > 0)];
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Cover image found for quiz '{quizTitle}' by photographer {photographer}")]
    private static partial void LogCoverImageFound(ILogger logger, string quizTitle, string photographer);

    [LoggerMessage(Level = LogLevel.Information, Message = "No cover image found for quiz '{quizTitle}'")]
    private static partial void LogCoverImageNotFound(ILogger logger, string quizTitle);
}