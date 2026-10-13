using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Features.Quizzes;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Sections.Commands;

/// <summary>
/// Adds a new question to a section by Spotify track ID.
/// - If the track is new to the database, creates a Song row (with preview URL via the lookup chain).
/// - Asks the AI to generate a question for the song in the section's theme.
/// - Links the new Question to the section with Order = next.
/// </summary>
public sealed record AddSpotifyTrackQuestionCommand : ICommand<QuestionDto>
{
    public required Guid SectionId { get; init; }
    public required string SpotifyTrackId { get; init; }
}

internal sealed class AddSpotifyTrackQuestionCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ISpotifyApiService spotifyApiService,
    IPreviewLookupService previewLookupService,
    IAiService aiService,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<AddSpotifyTrackQuestionCommand, QuestionDto>
{
    private const int MaxQuestionsPerSection = 50;

    public async Task<Result<QuestionDto>> Handle(AddSpotifyTrackQuestionCommand command, CancellationToken cancellationToken = default)
    {
        var section = await context.Sections
            .Include(x => x.Quizzes)
            .Include(x => x.Questions)
            .FirstOrDefaultAsync(x => x.Id == command.SectionId, cancellationToken)
            .ConfigureAwait(false);

        if (section is null)
        {
            return Result.Failure<QuestionDto>(SectionErrors.NotFound);
        }

        if (!currentUser.IsAdmin && !section.Quizzes.Any(q => q.OwnerId == currentUser.UserId))
        {
            return Result.Failure<QuestionDto>(SectionErrors.NotAuthorized);
        }

        // Check before the Spotify and AI calls, which are the expensive part
        if (section.Questions.Count >= MaxQuestionsPerSection)
        {
            return Result.Failure<QuestionDto>(SectionErrors.TooManyQuestions);
        }

        // Get or create the Song from Spotify metadata.
        var song = await context.Songs
            .FirstOrDefaultAsync(s => s.Identifier == command.SpotifyTrackId, cancellationToken)
            .ConfigureAwait(false);

        if (song is null)
        {
            var trackResult = await spotifyApiService.GetTrackAsync(command.SpotifyTrackId).ConfigureAwait(false);
            if (trackResult.IsFailure)
            {
                return Result.Failure<QuestionDto>(trackResult.ApplicationError);
            }

            var track = trackResult.Value;
            var previewUrl = track.PreviewUrl;
            if (string.IsNullOrEmpty(previewUrl))
            {
                var lookup = await previewLookupService
                    .LookupPreviewUrlAsync(track.Isrc, track.Artist, track.Title, cancellationToken)
                    .ConfigureAwait(false);
                previewUrl = lookup.IsSuccess ? lookup.Value : null;
            }

            song = new Song
            {
                Identifier = track.Identifier,
                Title = track.Title,
                Artist = track.Artist,
                Album = track.Album,
                Year = track.Year,
                Isrc = track.Isrc,
                PreviewUrl = previewUrl,
                IsOriginalReleaseVerified = false
            };
            context.Songs.Add(song);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        // Ask the AI for a question that fits the section.
        var aiResult = await aiService.GenerateSingleQuestionAsync(
                song,
                section.Title,
                section.Description,
                previousQuestion: null,
                previousAnswer: null)
            .ConfigureAwait(false);

        if (aiResult.IsFailure)
        {
            return Result.Failure<QuestionDto>(aiResult.ApplicationError);
        }

        var nextOrder = section.Questions.Count == 0 ? 0 : section.Questions.Max(q => q.Order) + 1;

        var question = new Question
        {
            SongId = song.Id,
            SongQuestion = aiResult.Value.Question,
            SongAnswer = aiResult.Value.Answer,
            Order = nextOrder
        };

        // Add the Question to its DbSet first so EF tracks it as Added with a generated Id
        // before we link it via the M2M join — otherwise the join insert can race the
        // Question insert and produce an FK violation on QuestionSection.QuestionsId.
        QuizModeration.RequireReapprovalAfterOwnerEdit(section.Quizzes, currentUser);
        context.Questions.Add(question);
        section.Questions.Add(question);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache(section.Quizzes, cacheInvalidation);

        return new QuestionDto
        {
            Id = question.Id,
            SongId = question.SongId,
            Question = question.SongQuestion,
            Answer = question.SongAnswer,
            Song = new SongDto
            {
                Id = song.Id,
                Identifier = song.Identifier,
                Title = song.Title,
                Artist = song.Artist,
                Album = song.Album,
                Year = song.Year,
                PreviewUrl = song.PreviewUrl
            }
        };
    }
}
