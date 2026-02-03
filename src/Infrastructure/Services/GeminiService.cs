using System.Text.Json;

using Application.Common.Interfaces;
using Application.Common.Models;

using Domain.Entities;

using Google.GenAI;
using Google.GenAI.Types;

using Infrastructure.Options;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using SharedKernel;
using SharedKernel.Errors;

using Environment = System.Environment;
using Type = Google.GenAI.Types.Type;

namespace Infrastructure.Services;

public partial class GeminiService(
    IOptions<GeminiOptions> options,
    ILogger<GeminiService> logger
) : IAiService
{
    public async Task<Result<SongInformation>> GetSongInformationAsync(string artist, string title)
    {
        var client = new Client(apiKey: options.Value.ApiKey);
        try
        {
            var songSchema = new Schema
            {
                Properties = new Dictionary<string, Schema>
                {
                    { "title", new Schema { Type = Type.STRING, Description = "Låtens titel" } },
                    { "artist", new Schema { Type = Type.STRING, Description = "Artist eller band" } },
                    { "releasedate", new Schema { Type = Type.INTEGER, Description = "Utgivningsår" } },
                    { "album", new Schema { Type = Type.STRING, Description = "Album låten först släpptes på" } },
                    { "question", new Schema { Type = Type.STRING, Description = "Triviafrågan på svenska" } },
                    { "answer", new Schema { Type = Type.STRING, Description = "Svaret på frågan" } }
                },
                Required = ["title", "artist", "releasedate", "album", "question", "answer"],
                Title = "SongInformation",
                Type = Type.OBJECT
            };

            var prompt = $"""
                Du är en musikexpert som skapar triviafrågor för en musikquiz.

                Ge mig information om denna låt:
                - Artist: {artist}
                - Titel: {title}

                Skapa EN triviafråga om låten som följer dessa regler:
                1. Frågan får INTE handla om låtens titel, artist, utgivningsår eller genre
                2. Svaret ska vara ETT ord eller ett kort svar (max 3 ord)
                3. Svaret får INTE finnas i låtens titel eller artistens namn
                4. Frågan ska vara medel till svår - inte allmänkunskap

                Bra frågetyper:
                - En intressant anekdot om låten eller artisten
                - Något oväntat kopplat till artistnamnet (t.ex. för "Queen" - fråga om drottningar i historia)
                - Ett historiskt faktum från året låten släpptes

                Exempel på BRA frågor:
                - "Vilken brittisk forskare upptäckte penicillinet 1928?" (för en låt från 1928)
                - "Vad kallas en grupp lejon?" (för artisten "Lion King" - svar: flock)

                Exempel på DÅLIGA frågor (undvik dessa):
                - "Vad använder man för att gå?" (för grundläggande)
                - "Vilken färg har solen?" (för lätt)
                - "Vem sjunger denna låt?" (avslöjar artisten)
                """;

            var response = await client.Models.GenerateContentAsync(
                model: options.Value.ModelName,
                contents: prompt,
                config: new GenerateContentConfig
                {
                    ResponseMimeType = "application/json",
                    ResponseSchema = songSchema,
                    Temperature = 0.8f
                }).ConfigureAwait(false);

            if (response.Candidates == null)
            {
                LogNoCandidatesForSong(logger, artist, title);
                return Result.Failure<SongInformation>(GeminiErrors.NoCandidates);
            }

            var content = response.Candidates.FirstOrDefault()?.Content;
            if (content?.Parts == null)
            {
                LogNoContentForSong(logger, artist, title);
                return Result.Failure<SongInformation>(GeminiErrors.NoContent);
            }

            var text = content.Parts.FirstOrDefault()?.Text;

            if (text == null)
            {
                LogNoTextForSong(logger, artist, title);
                return Result.Failure<SongInformation>(GeminiErrors.NoText);
            }

            var songInformation = JsonSerializer.Deserialize<SongInformation>(text, JsonSerializerOptions);
            if (songInformation == null)
            {
                LogDeserializationFailedForSong(logger, artist, title);
                return Result.Failure<SongInformation>(GeminiErrors.DeserializationFailed);
            }
            
            return songInformation;
        }
        finally
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }

    public async Task<Result<QuizInformation>> GetQuizInformationAsync(Song[] songs)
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
                    { "decisiveanswer", new Schema { Type = Type.STRING, Description = "Svar (ett tal)" } }
                },
                Required = ["title", "description", "sections", "decisivequestion", "decisiveanswer"],
                Type = Type.OBJECT
            };

            var config = new GenerateContentConfig
            {
                ResponseSchema = quizSchema,
                ResponseMimeType = "application/json",
                Temperature = 0.8f
            };

            var songList = string.Join(Environment.NewLine,
                songs.Select(s => $"- Id: {s.Id} | Artist: {s.Artist} | Titel: {s.Title} | År: {s.Year}"));

            var prompt = $"""
                Du är en quizmaster som skapar musikquiz på svenska. Skapa ett quiz baserat på låtarna nedan.

                ## STRUKTUR
                - Gruppera låtarna i 2-4 sektioner baserat på tydliga teman
                - Varje sektion: 2-4 låtar med EN fråga per låt
                - Totalt: en titel, beskrivning, sektioner med frågor, och en avgörande fråga

                ## GRUPPERINGSTEMAN (välj tydliga kopplingar)
                - Samma årtionde (t.ex. "80-talets hits")
                - Liknande artistnamn-tema (t.ex. djur: "The Eagles", "Scorpions")
                - Samma land/region
                - Musikalisk era eller röd tråd

                ## FRÅGEREGLER
                Varje fråga ska:
                1. INTE handla om låtens titel eller artist (detta visas separat i quizet)
                2. INTE vara ja/nej eller multiple choice
                3. Ha ett konkret, entydigt svar (1-3 ord)
                4. Vara medel till svår - INTE allmänkunskap eller självklarheter

                ## FRÅGETYPER (använd alla tre typer, blanda i quizet)
                
                1. **Anekdot** (minst 2 frågor): Intressant fakta om artisten/bandet utan att avslöja vem
                   Exempel: "Denna brittiska artists bröllop med en fotbollsspelare 1999 blev världsnyheter. Vad heter hon i förnamn?"
                
                2. **Ordlek på artistnamn** (minst 1 fråga): Relatera till något i artistens namn
                   Exempel för "Queen": "Vilken brittisk drottning regerade längst före Elizabeth II?"
                   Exempel för "Eagles": "Vad kallas en örns bo?"
                
                3. **Historiskt från utgivningsåret** (minst 1 fråga): Något som hände samma år
                   Exempel: "Vilket land vann fotbolls-VM 1986?" (för en låt från 1986)

                ## SEKTIONSTITLAR OCH BESKRIVNINGAR
                - Ska antyda temat UTAN att avslöja låtar eller artister
                - BRA: "Djurriket rockar", "Svängiga 80-talet", "Brittisk invasion"
                - DÅLIGT: "Låtar av Queen och Eagles", "Hits från 1985"

                ## AVGÖRANDE FRÅGA
                En fråga där svaret är ett tal som går att uppskatta men är svårt att veta exakt.
                - BRA: "Hur många trappsteg har Eiffeltornet?" (svar: 1665)
                - BRA: "Hur många öar har Filippinerna?" (svar: 7641)
                - BRA: "Hur många dagar tog det att spela in Beatles album Abbey Road?" (svar: cirka 40)
                - DÅLIGT: Frågor om quizets innehåll eller godtyckliga tal

                ## LÅTAR
                {songList}
                """;

            var response = await client.Models.GenerateContentAsync(
                    model: options.Value.ModelName,
                    contents: prompt,
                    config: config)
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
        catch (HttpRequestException e)
        {
            LogQuizGenerationRequestFailed(logger, e);
            return Result.Failure<QuizInformation>(GeminiErrors.RequestFailed(e.Message));
        }
        catch (JsonException e)
        {
            LogQuizGenerationRequestFailed(logger, e);
            return Result.Failure<QuizInformation>(GeminiErrors.DeserializationFailed);
        }
        catch (OperationCanceledException e)
        {
            LogQuizGenerationRequestFailed(logger, e);
            return Result.Failure<QuizInformation>(GeminiErrors.RequestFailed("Operation was cancelled"));
        }
        finally
        {
            await client.DisposeAsync().ConfigureAwait(false);
        }
    }

    private static readonly JsonSerializerOptions JsonSerializerOptions = new() { PropertyNameCaseInsensitive = true };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini API returned no candidates for song: {artist} - {title}")]
    private static partial void LogNoCandidatesForSong(ILogger logger, string artist, string title);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini API response contained no content for song: {artist} - {title}")]
    private static partial void LogNoContentForSong(ILogger logger, string artist, string title);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini API response contained no text for song: {artist} - {title}")]
    private static partial void LogNoTextForSong(ILogger logger, string artist, string title);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to deserialize Gemini response for song: {artist} - {title}")]
    private static partial void LogDeserializationFailedForSong(ILogger logger, string artist, string title);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini API returned empty response for quiz generation")]
    private static partial void LogEmptyResponseForQuizGeneration(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to deserialize Gemini quiz response")]
    private static partial void LogDeserializationFailedForQuiz(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "Gemini API request failed for quiz generation")]
    private static partial void LogQuizGenerationRequestFailed(ILogger logger, Exception exception);
}