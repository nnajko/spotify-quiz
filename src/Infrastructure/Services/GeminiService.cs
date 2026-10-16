using System.Security.Cryptography;
using System.Text.Json;

using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Entities;
using Domain.Enums;

using Google.GenAI;
using Google.GenAI.Types;

using Infrastructure.Options;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Polly;
using Polly.Retry;

using SharedKernel;
using SharedKernel.Errors;

using Type = Google.GenAI.Types.Type;

namespace Infrastructure.Services;

public partial class GeminiService(
    IOptions<GeminiOptions> options,
    ILogger<GeminiService> logger
) : IAiService
{
    private static readonly JsonSerializerOptions JsonSerializerOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<Result<IReadOnlyList<BatchSongInformationItem>>> GetBatchSongInformationAsync(Song[] songs)
    {
        var batchSize = options.Value.BatchSize;
        var timeoutSeconds = options.Value.TimeoutSeconds;

        var retryPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromSeconds(2),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder()
                    .Handle<HttpRequestException>()
                    .Handle<TaskCanceledException>()
                    .Handle<OperationCanceledException>()
                    .Handle<ServerError>(),
                OnRetry = args =>
                {
                    LogRetryAttempt(logger, args.AttemptNumber, args.Outcome.Exception?.Message ?? "Unknown error");
                    return ValueTask.CompletedTask;
                }
            })
            .Build();

        var allResults = new List<BatchSongInformationItem>();
        var chunks = songs.Chunk(batchSize).ToArray();

        LogStartingBatchProcessing(logger, songs.Length, chunks.Length, batchSize);

        for (var i = 0; i < chunks.Length; i++)
        {
            var chunk = chunks[i];
            LogProcessingBatch(logger, i + 1, chunks.Length, chunk.Length);

            try
            {
                var batchResult = await retryPipeline.ExecuteAsync(async ct =>
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

                    return await ProcessSongBatchAsync(chunk, cts.Token).ConfigureAwait(false);
                }).ConfigureAwait(false);

                if (batchResult.IsFailure)
                {
                    LogBatchFailed(logger, i + 1, chunks.Length, batchResult.ApplicationError.Message);
                    return Result.Failure<IReadOnlyList<BatchSongInformationItem>>(batchResult.ApplicationError);
                }

                allResults.AddRange(batchResult.Value);
                LogBatchCompleted(logger, i + 1, chunks.Length, batchResult.Value.Count);
            }
            catch (ServerError ex)
            {
                // 5xx after all retries — surface a friendly "service is busy" message.
                LogBatchExhaustedRetries(logger, i + 1, chunks.Length, ex);
                return Result.Failure<IReadOnlyList<BatchSongInformationItem>>(GeminiErrors.ServiceOverloaded);
            }
            catch (ClientError ex)
            {
                // 4xx — not transient. Log and surface a generic failure (likely a bug in our request).
                LogBatchExhaustedRetries(logger, i + 1, chunks.Length, ex);
                return Result.Failure<IReadOnlyList<BatchSongInformationItem>>(
                    GeminiErrors.RequestFailed($"Batch {i + 1}/{chunks.Length} rejected by AI service: {ex.Message}"));
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
            {
                // All retries exhausted
                LogBatchExhaustedRetries(logger, i + 1, chunks.Length, ex);
                return Result.Failure<IReadOnlyList<BatchSongInformationItem>>(
                    GeminiErrors.RequestFailed($"Batch {i + 1}/{chunks.Length} failed after all retries: {ex.Message}"));
            }
        }

        LogAllBatchesCompleted(logger, allResults.Count, songs.Length);
        return allResults.AsReadOnly();
    }

    private async Task<Result<IReadOnlyList<BatchSongInformationItem>>> ProcessSongBatchAsync(
        Song[] songs,
        CancellationToken cancellationToken)
    {
        var client = new Client(apiKey: options.Value.ApiKey);
        try
        {
            var songItemSchema = new Schema
            {
                Properties = new Dictionary<string, Schema>
                {
                    { "id", new Schema { Type = Type.STRING, Description = "The song ID from the input list" } },
                    { "album", new Schema { Type = Type.STRING, Description = "The FIRST studio album this song appeared on (not compilations, greatest hits, remasters, or re-recordings)" } },
                    { "releasedate", new Schema { Type = Type.INTEGER, Description = "The year the song was FIRST commercially released (single or album, whichever came first)" } },
                    { "confidence", new Schema { Type = Type.STRING, Description = "high, medium, or low - how confident you are this is the true original release" } },
                },
                Required = ["id", "album", "releasedate", "confidence"],
                Type = Type.OBJECT
            };

            var responseSchema = new Schema
            {
                Type = Type.ARRAY,
                Items = songItemSchema
            };

            var songList = string.Join(System.Environment.NewLine,
                songs.Select(s => $"- Id: {s.Id} | Artist: {s.Artist} | Title: {s.Title} | Spotify Album: \"{s.Album}\" | Spotify Year: {s.Year}"));

            var prompt = $"""
                You are a music historian. Find the ORIGINAL release information for these songs.

                ## YOUR TASK
                For each song, return the ORIGINAL release year and album - meaning the FIRST time this song was publicly released.

                ## RULES

                1. **Year**: Return the year the song was FIRST commercially released (single or album, whichever came first).
                2. **Album**: Return the FIRST studio album the song appeared on (not the single).
                   - If the song was never on a studio album, return the single name as the album.
                3. **Album name**: Return the CLEAN album name without edition suffixes.
                   - CORRECT: "Abbey Road"
                   - WRONG: "Abbey Road (2019 Remaster)", "Abbey Road (Remastered)"

                ## THESE ARE NOT ORIGINAL RELEASES - ALWAYS LOOK PAST THEM
                - Remastered versions: "(Remaster)", "(Remastered)", "(20XX Remaster)", "(20XX Remastered)"
                - Re-recorded versions: "(Taylor's Version)", "(Re-recorded)"
                - Deluxe/expanded editions: "(Deluxe)", "(Deluxe Edition)", "(Super Deluxe)", "(Expanded Edition)"
                - Compilations: "Greatest Hits", "Best Of", "The Collection", "Gold", "Legend", "The Essential", "Chronicles"
                - Live albums: "(Live)", "(Live at...)", "(Live from...)"
                - Box sets, anthologies, anniversary editions: "(50th Anniversary)", "(Box Set)"

                ## EXAMPLES

                | Spotify Input | Correct Year | Correct Album |
                |---|---|---|
                | "Come Together" from "Abbey Road (2019 Remaster)" year 2019 | 1969 | Abbey Road |
                | "Shake It Off" from "1989 (Taylor's Version)" year 2023 | 2014 | 1989 |
                | "Bohemian Rhapsody" from "Greatest Hits" year 1981 | 1975 | A Night at the Opera |
                | "Hotel California" from "Hotel California (2013 Remaster)" year 2013 | 1977 | Hotel California |
                | "Billie Jean" from "Thriller 25 Super Deluxe" year 2008 | 1982 | Thriller |
                | "Dancing Queen" from "Gold: Greatest Hits" year 1992 | 1976 | Arrival |
                | "Smells Like Teen Spirit" from "Nevermind (Remastered)" year 2021 | 1991 | Nevermind |
                | "Under Pressure" from "Hot Space" year 1982 | 1981 | Hot Space |

                ## VALIDATION HINTS
                - If the Spotify year seems much more recent than when the artist was active, it is almost certainly a remaster or compilation.
                - If the Spotify album name contains keywords like "Remaster", "Greatest", "Best Of", "Deluxe", "Version", strip them and find the original.
                - If the Spotify data already looks like the original release (reasonable year, clean album name), return it as-is with high confidence.

                ## CONFIDENCE LEVELS
                - **high**: Well-known song, you are certain of the original release.
                - **medium**: Likely correct but some uncertainty (complex release history, lesser-known song).
                - **low**: Uncertain (obscure song, conflicting sources, regional release variations).

                ## SONGS TO PROCESS ({songs.Length} total)
                {songList}

                Return results for ALL {songs.Length} songs. Use the exact same Id values from the input.
                """;

            var response = await client.Models.GenerateContentAsync(
                model: options.Value.EffectiveSongInfoModelName,
                contents: prompt,
                config: new GenerateContentConfig
                {
                    ResponseMimeType = "application/json",
                    ResponseSchema = responseSchema,
                    Temperature = 0.0f
                }).WaitAsync(cancellationToken).ConfigureAwait(false);

            if (response.Candidates == null)
            {
                LogNoCandidatesForBatchSongs(logger, songs.Length);
                return Result.Failure<IReadOnlyList<BatchSongInformationItem>>(GeminiErrors.NoCandidates);
            }

            var content = response.Candidates.FirstOrDefault()?.Content;
            if (content?.Parts == null)
            {
                LogNoContentForBatchSongs(logger, songs.Length);
                return Result.Failure<IReadOnlyList<BatchSongInformationItem>>(GeminiErrors.NoContent);
            }

            var text = content.Parts.FirstOrDefault()?.Text;
            if (text == null)
            {
                LogNoTextForBatchSongs(logger, songs.Length);
                return Result.Failure<IReadOnlyList<BatchSongInformationItem>>(GeminiErrors.NoText);
            }

            var batchResult = JsonSerializer.Deserialize<List<BatchSongInformationItem>>(text, JsonSerializerOptions);
            if (batchResult == null)
            {
                LogDeserializationFailedForBatchSongs(logger, songs.Length);
                return Result.Failure<IReadOnlyList<BatchSongInformationItem>>(GeminiErrors.DeserializationFailed);
            }

            return batchResult.AsReadOnly();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or ServerError)
        {
            // Let these propagate so Polly can retry them
            throw;
        }
        catch (JsonException e)
        {
            LogBatchSongRequestFailed(logger, e);
            return Result.Failure<IReadOnlyList<BatchSongInformationItem>>(GeminiErrors.DeserializationFailed);
        }
        finally
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }

    public async Task<Result<QuizInformation>> GetQuizInformationAsync(Song[] songs, QuizStyle style = QuizStyle.Classic, QuizPromptExtras? extras = null)
    {
        var timeoutSeconds = options.Value.TimeoutSeconds;

        var retryPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromSeconds(2),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder()
                    .Handle<HttpRequestException>()
                    .Handle<TaskCanceledException>()
                    .Handle<OperationCanceledException>()
                    .Handle<ServerError>(),
                OnRetry = args =>
                {
                    LogRetryAttempt(logger, args.AttemptNumber, args.Outcome.Exception?.Message ?? "Unknown error");
                    return ValueTask.CompletedTask;
                }
            })
            .Build();

        try
        {
            return await retryPipeline.ExecuteAsync(async ct =>
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

                return await ProcessQuizGenerationAsync(songs, style, extras, cts.Token).ConfigureAwait(false);
            }).ConfigureAwait(false);
        }
        catch (ServerError ex)
        {
            LogQuizGenerationRequestFailed(logger, ex);
            return Result.Failure<QuizInformation>(GeminiErrors.ServiceOverloaded);
        }
        catch (ClientError ex)
        {
            LogQuizGenerationRequestFailed(logger, ex);
            return Result.Failure<QuizInformation>(
                GeminiErrors.RequestFailed($"Quiz generation rejected by AI service: {ex.Message}"));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            LogQuizGenerationRequestFailed(logger, ex);
            return Result.Failure<QuizInformation>(GeminiErrors.RequestFailed($"Quiz generation failed after all retries: {ex.Message}"));
        }
    }

    private async Task<Result<QuizInformation>> ProcessQuizGenerationAsync(
        Song[] songs,
        QuizStyle style,
        QuizPromptExtras? extras,
        CancellationToken cancellationToken)
    {
        var client = new Client(apiKey: options.Value.ApiKey);
        try
        {
            var questionSchema = new Schema
            {
                Properties = new Dictionary<string, Schema>
                {
                    { "id", new Schema { Type = Type.STRING, Description = "Låtens Id från listan" } },
                    { "question", new Schema { Type = Type.STRING, Description = "Triviafrågan på svenska" } },
                    { "answer", new Schema { Type = Type.STRING, Description = "Svaret på frågan" } }
                },
                Required = ["id", "question", "answer"],
                Type = Type.OBJECT
            };

            var sectionSchema = new Schema
            {
                Properties = new Dictionary<string, Schema>
                {
                    { "title", new Schema { Type = Type.STRING, Description = "Sektionens titel" } },
                    { "description", new Schema { Type = Type.STRING, Description = "Kort beskrivning av temat" } },
                    { "questions", new Schema { Type = Type.ARRAY, Items = questionSchema } }
                },
                Required = ["title", "description", "questions"],
                Type = Type.OBJECT
            };

            var quizSchema = new Schema
            {
                Properties = new Dictionary<string, Schema>
                {
                    { "title", new Schema { Type = Type.STRING, Description = "Quizets titel" } },
                    { "description", new Schema { Type = Type.STRING, Description = "Quizets beskrivning" } },
                    { "sections", new Schema { Type = Type.ARRAY, Items = sectionSchema } },
                    { "decisivequestion", new Schema { Type = Type.STRING, Description = "Avgörande fråga" } },
                    { "decisiveanswer", new Schema { Type = Type.STRING, Description = "Svar (ett tal)" } },
                    { "imagesearchkeywords", new Schema { Type = Type.STRING, Description = "3-5 English keywords for stock photo search, comma-separated, describing the quiz mood/theme" } }
                },
                Required = ["title", "description", "sections", "decisivequestion", "decisiveanswer", "imagesearchkeywords"],
                Type = Type.OBJECT
            };

            var config = new GenerateContentConfig
            {
                ResponseSchema = quizSchema,
                ResponseMimeType = "application/json",
                Temperature = 0.8f
            };

            // Random decisive-question category so tie-breakers vary between quizzes
            var categories = QuizPrompts.DecisiveCategories;
            var decisive = categories[RandomNumberGenerator.GetInt32(categories.Count)];
            var prompt = QuizPrompts.BuildQuizPrompt(songs, style, decisive, extras);

            var response = await client.Models.GenerateContentAsync(
                    model: options.Value.ModelName,
                    contents: prompt,
                    config: config)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);

            var answerPart = response.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text;

            if (string.IsNullOrEmpty(answerPart))
            {
                LogEmptyResponseForQuizGeneration(logger);
                return Result.Failure<QuizInformation>(GeminiErrors.NoContent);
            }

            var quizInformation = JsonSerializer.Deserialize<QuizInformation>(answerPart, JsonSerializerOptions);

            if (quizInformation == null)
            {
                LogDeserializationFailedForQuiz(logger);
                return Result.Failure<QuizInformation>(GeminiErrors.DeserializationFailed);
            }

            return quizInformation;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or ServerError)
        {
            // Let these propagate so Polly can retry them
            throw;
        }
        catch (JsonException e)
        {
            LogQuizGenerationRequestFailed(logger, e);
            return Result.Failure<QuizInformation>(GeminiErrors.DeserializationFailed);
        }
        finally
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }

    public Task<Result<TriviaQuizInformation>> GetTriviaQuizAsync(
        string topic,
        int questionCount,
        QuizStyle style = QuizStyle.Classic,
        QuizPromptExtras? extras = null)
    {
        var questionSchema = new Schema
        {
            Properties = new Dictionary<string, Schema>
            {
                { "question", new Schema { Type = Type.STRING, Description = "Frågan på svenska" } },
                { "correctanswer", new Schema { Type = Type.STRING, Description = "Det enda rätta svaret (1-5 ord)" } },
                {
                    "wronganswers",
                    new Schema
                    {
                        Type = Type.ARRAY,
                        Items = new Schema { Type = Type.STRING },
                        MinItems = 3,
                        MaxItems = 3,
                        Description = "Exakt tre rimliga men otvetydigt felaktiga svar"
                    }
                }
            },
            Required = ["question", "correctanswer", "wronganswers"],
            Type = Type.OBJECT
        };

        var sectionSchema = new Schema
        {
            Properties = new Dictionary<string, Schema>
            {
                { "title", new Schema { Type = Type.STRING, Description = "Sektionens titel" } },
                { "description", new Schema { Type = Type.STRING, Description = "Kort beskrivning av sektionen" } },
                { "questions", new Schema { Type = Type.ARRAY, Items = questionSchema } }
            },
            Required = ["title", "description", "questions"],
            Type = Type.OBJECT
        };

        var quizSchema = new Schema
        {
            Properties = new Dictionary<string, Schema>
            {
                { "title", new Schema { Type = Type.STRING, Description = "Quizets titel" } },
                { "description", new Schema { Type = Type.STRING, Description = "Quizets beskrivning" } },
                { "sections", new Schema { Type = Type.ARRAY, Items = sectionSchema } },
                { "decisivequestion", new Schema { Type = Type.STRING, Description = "Avgörande fråga" } },
                { "decisiveanswer", new Schema { Type = Type.STRING, Description = "Svar (ett tal)" } },
                { "imagesearchkeywords", new Schema { Type = Type.STRING, Description = "3-5 English keywords for stock photo search, comma-separated" } }
            },
            Required = ["title", "description", "sections", "decisivequestion", "decisiveanswer", "imagesearchkeywords"],
            Type = Type.OBJECT
        };

        var categories = QuizPrompts.DecisiveCategories;
        var decisive = categories[RandomNumberGenerator.GetInt32(categories.Count)];
        var prompt = QuizPrompts.BuildTriviaPrompt(topic, questionCount, style, decisive, extras);

        // Lower temperature than music quizzes: trivia is all about getting the facts right.
        return GenerateJsonWithRetryAsync<TriviaQuizInformation>(prompt, quizSchema, temperature: 0.6f);
    }

    public Task<Result<TriviaQuestionInformation>> GenerateSingleTriviaQuestionAsync(
        string topic,
        string sectionTitle,
        string? previousQuestion,
        IReadOnlyList<string> otherQuestions,
        QuizStyle style = QuizStyle.Classic)
    {
        var schema = new Schema
        {
            Properties = new Dictionary<string, Schema>
            {
                { "question", new Schema { Type = Type.STRING, Description = "Frågan på svenska" } },
                { "correctanswer", new Schema { Type = Type.STRING, Description = "Det enda rätta svaret (1-5 ord)" } },
                {
                    "wronganswers",
                    new Schema
                    {
                        Type = Type.ARRAY,
                        Items = new Schema { Type = Type.STRING },
                        MinItems = 3,
                        MaxItems = 3,
                        Description = "Exakt tre rimliga men otvetydigt felaktiga svar"
                    }
                }
            },
            Required = ["question", "correctanswer", "wronganswers"],
            Type = Type.OBJECT
        };

        var prompt = QuizPrompts.BuildSingleTriviaQuestionPrompt(topic, sectionTitle, previousQuestion, otherQuestions, style);
        return GenerateJsonWithRetryAsync<TriviaQuestionInformation>(prompt, schema, temperature: 0.8f);
    }

    /// <summary>One JSON-schema generation with the same retry and timeout rules as quiz generation.</summary>
    private async Task<Result<T>> GenerateJsonWithRetryAsync<T>(string prompt, Schema schema, float temperature)
        where T : class
    {
        var timeoutSeconds = options.Value.TimeoutSeconds;
        var retryPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromSeconds(2),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder()
                    .Handle<HttpRequestException>()
                    .Handle<TaskCanceledException>()
                    .Handle<OperationCanceledException>()
                    .Handle<ServerError>(),
                OnRetry = args =>
                {
                    LogRetryAttempt(logger, args.AttemptNumber, args.Outcome.Exception?.Message ?? "Unknown error");
                    return ValueTask.CompletedTask;
                }
            })
            .Build();

        try
        {
            return await retryPipeline.ExecuteAsync(async ct =>
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

                var client = new Client(apiKey: options.Value.ApiKey);
                try
                {
                    var response = await client.Models.GenerateContentAsync(
                            model: options.Value.ModelName,
                            contents: prompt,
                            config: new GenerateContentConfig
                            {
                                ResponseSchema = schema,
                                ResponseMimeType = "application/json",
                                Temperature = temperature
                            })
                        .WaitAsync(cts.Token)
                        .ConfigureAwait(false);

                    var text = response.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text;
                    if (string.IsNullOrEmpty(text))
                    {
                        LogEmptyResponseForQuizGeneration(logger);
                        return Result.Failure<T>(GeminiErrors.NoContent);
                    }

                    var value = JsonSerializer.Deserialize<T>(text, JsonSerializerOptions);
                    if (value is null)
                    {
                        LogDeserializationFailedForQuiz(logger);
                        return Result.Failure<T>(GeminiErrors.DeserializationFailed);
                    }

                    return Result.Success(value);
                }
                catch (JsonException e)
                {
                    LogQuizGenerationRequestFailed(logger, e);
                    return Result.Failure<T>(GeminiErrors.DeserializationFailed);
                }
                finally
                {
                    await client.DisposeAsync().ConfigureAwait(false);
                }
            }).ConfigureAwait(false);
        }
        catch (ServerError ex)
        {
            LogQuizGenerationRequestFailed(logger, ex);
            return Result.Failure<T>(GeminiErrors.ServiceOverloaded);
        }
        catch (ClientError ex)
        {
            LogQuizGenerationRequestFailed(logger, ex);
            return Result.Failure<T>(GeminiErrors.RequestFailed($"Generation rejected by AI service: {ex.Message}"));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            LogQuizGenerationRequestFailed(logger, ex);
            return Result.Failure<T>(GeminiErrors.RequestFailed($"Generation failed after all retries: {ex.Message}"));
        }
    }

    public async Task<Result<SingleQuestionInformation>> GenerateSingleQuestionAsync(
        Song song,
        string sectionTitle,
        string sectionDescription,
        string? previousQuestion,
        string? previousAnswer,
        QuizStyle style = QuizStyle.Classic)
    {
        var timeoutSeconds = options.Value.TimeoutSeconds;

        var retryPipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromSeconds(2),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder()
                    .Handle<HttpRequestException>()
                    .Handle<TaskCanceledException>()
                    .Handle<OperationCanceledException>()
                    .Handle<ServerError>(),
                OnRetry = args =>
                {
                    LogRetryAttempt(logger, args.AttemptNumber, args.Outcome.Exception?.Message ?? "Unknown error");
                    return ValueTask.CompletedTask;
                }
            })
            .Build();

        try
        {
            return await retryPipeline.ExecuteAsync(async ct =>
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

                return await ProcessSingleQuestionAsync(song, sectionTitle, sectionDescription, previousQuestion, previousAnswer, style, cts.Token).ConfigureAwait(false);
            }).ConfigureAwait(false);
        }
        catch (ServerError ex)
        {
            LogSingleQuestionRequestFailed(logger, ex);
            return Result.Failure<SingleQuestionInformation>(GeminiErrors.ServiceOverloaded);
        }
        catch (ClientError ex)
        {
            LogSingleQuestionRequestFailed(logger, ex);
            return Result.Failure<SingleQuestionInformation>(
                GeminiErrors.RequestFailed($"Regeneration rejected by AI service: {ex.Message}"));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            LogSingleQuestionRequestFailed(logger, ex);
            return Result.Failure<SingleQuestionInformation>(GeminiErrors.RequestFailed($"Single-question regeneration failed after all retries: {ex.Message}"));
        }
    }

    private async Task<Result<SingleQuestionInformation>> ProcessSingleQuestionAsync(
        Song song,
        string sectionTitle,
        string sectionDescription,
        string? previousQuestion,
        string? previousAnswer,
        QuizStyle style,
        CancellationToken cancellationToken)
    {
        var client = new Client(apiKey: options.Value.ApiKey);
        try
        {
            var schema = new Schema
            {
                Properties = new Dictionary<string, Schema>
                {
                    { "question", new Schema { Type = Type.STRING, Description = "Triviafrågan på svenska" } },
                    { "answer", new Schema { Type = Type.STRING, Description = "Svaret på frågan (1-3 ord)" } }
                },
                Required = ["question", "answer"],
                Type = Type.OBJECT
            };

            var config = new GenerateContentConfig
            {
                ResponseSchema = schema,
                ResponseMimeType = "application/json",
                Temperature = 0.9f
            };

            var prompt = QuizPrompts.BuildSingleQuestionPrompt(
                song, sectionTitle, sectionDescription, style, previousQuestion, previousAnswer);

            var response = await client.Models.GenerateContentAsync(
                    model: options.Value.ModelName,
                    contents: prompt,
                    config: config)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);

            var answerPart = response.Candidates?.FirstOrDefault()?.Content?.Parts?.FirstOrDefault()?.Text;

            if (string.IsNullOrEmpty(answerPart))
            {
                return Result.Failure<SingleQuestionInformation>(GeminiErrors.NoContent);
            }

            var info = JsonSerializer.Deserialize<SingleQuestionInformation>(answerPart, JsonSerializerOptions);

            if (info is null)
            {
                return Result.Failure<SingleQuestionInformation>(GeminiErrors.DeserializationFailed);
            }

            return info;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException or ServerError)
        {
            throw;
        }
        catch (JsonException e)
        {
            LogSingleQuestionRequestFailed(logger, e);
            return Result.Failure<SingleQuestionInformation>(GeminiErrors.DeserializationFailed);
        }
        finally
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }

    // Batch processing logs
    [LoggerMessage(Level = LogLevel.Information, Message = "Starting batch processing: {totalSongs} songs in {batchCount} batches of {batchSize}")]
    private static partial void LogStartingBatchProcessing(ILogger logger, int totalSongs, int batchCount, int batchSize);

    [LoggerMessage(Level = LogLevel.Information, Message = "Processing batch {batchNumber}/{totalBatches} ({songCount} songs)")]
    private static partial void LogProcessingBatch(ILogger logger, int batchNumber, int totalBatches, int songCount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Batch {batchNumber}/{totalBatches} completed successfully ({resultCount} results)")]
    private static partial void LogBatchCompleted(ILogger logger, int batchNumber, int totalBatches, int resultCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Batch {batchNumber}/{totalBatches} failed: {errorMessage}")]
    private static partial void LogBatchFailed(ILogger logger, int batchNumber, int totalBatches, string errorMessage);

    [LoggerMessage(Level = LogLevel.Error, Message = "Batch {batchNumber}/{totalBatches} failed after all retries")]
    private static partial void LogBatchExhaustedRetries(ILogger logger, int batchNumber, int totalBatches, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "All batches completed: {totalResults}/{totalSongs} results")]
    private static partial void LogAllBatchesCompleted(ILogger logger, int totalResults, int totalSongs);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Retry attempt {attemptNumber}: {errorMessage}")]
    private static partial void LogRetryAttempt(ILogger logger, int attemptNumber, string errorMessage);

    // Single batch Gemini response logs
    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini API returned no candidates for batch of {songCount} songs")]
    private static partial void LogNoCandidatesForBatchSongs(ILogger logger, int songCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini API response contained no content for batch of {songCount} songs")]
    private static partial void LogNoContentForBatchSongs(ILogger logger, int songCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini API response contained no text for batch of {songCount} songs")]
    private static partial void LogNoTextForBatchSongs(ILogger logger, int songCount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to deserialize Gemini batch response for {songCount} songs")]
    private static partial void LogDeserializationFailedForBatchSongs(ILogger logger, int songCount);

    [LoggerMessage(Level = LogLevel.Error, Message = "Gemini API request failed for batch song information")]
    private static partial void LogBatchSongRequestFailed(ILogger logger, Exception exception);

    // Quiz generation logs
    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini API returned empty response for quiz generation")]
    private static partial void LogEmptyResponseForQuizGeneration(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to deserialize Gemini quiz response")]
    private static partial void LogDeserializationFailedForQuiz(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Gemini API request failed for quiz generation")]
    private static partial void LogQuizGenerationRequestFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Gemini API request failed for single-question regeneration")]
    private static partial void LogSingleQuestionRequestFailed(ILogger logger, Exception exception);
}