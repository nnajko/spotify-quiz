using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.DTOs;
using Application.Common.Interfaces;
using Application.Common.Models;
using Application.Features.Quizzes;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Questions.Commands;

/// <summary>
/// Swaps a question's song for another song from the quiz's source playlists (preferring songs
/// with a preview clip) and lets the AI write a new question for it. Counts as a regeneration.
/// </summary>
public sealed record ReplaceQuestionSongCommand : ICommand<QuestionDto>
{
    public required Guid QuizId { get; init; }
    public required Guid QuestionId { get; init; }
}

internal sealed class ReplaceQuestionSongCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IAiService aiService,
    ISpotifyApiService spotifyApiService,
    IPreviewLookupService previewLookupService,
    IQuizSettings quizSettings,
    ICacheInvalidationService cacheInvalidation
) : ICommandHandler<ReplaceQuestionSongCommand, QuestionDto>
{
    // Pick among a few candidates so one with a preview is very likely, without many lookups.
    private const int CandidatesToConsider = 4;

    public async Task<Result<QuestionDto>> Handle(ReplaceQuestionSongCommand command, CancellationToken cancellationToken = default)
    {
        var quiz = await context.Quizzes
            .Include(q => q.Sections)
                .ThenInclude(s => s.Questions)
            .FirstOrDefaultAsync(q => q.Id == command.QuizId, cancellationToken)
            .ConfigureAwait(false);

        if (quiz is null || (!currentUser.IsAdmin && quiz.OwnerId != currentUser.UserId))
        {
            return Result.Failure<QuestionDto>(QuizErrors.NotFound);
        }

        var section = quiz.Sections.FirstOrDefault(s => s.Questions.Any(q => q.Id == command.QuestionId));
        var question = section?.Questions.First(q => q.Id == command.QuestionId);
        if (section is null || question is null)
        {
            return Result.Failure<QuestionDto>(QuestionErrors.NotFound);
        }

        if (string.IsNullOrWhiteSpace(quiz.SourcePlaylistIds))
        {
            return Result.Failure<QuestionDto>(QuizErrors.NoSourcePlaylists);
        }

        if (quiz.RegenerationsUsed >= quizSettings.RegenerationCap)
        {
            return Result.Failure<QuestionDto>(QuizErrors.RegenerationLimitReached);
        }

        var candidatesResult = await GetReplacementCandidatesAsync(quiz, cancellationToken).ConfigureAwait(false);
        if (candidatesResult.IsFailure)
        {
            return Result.Failure<QuestionDto>(candidatesResult.ApplicationError);
        }

        var picker = new PreviewAwareTrackPicker(context, previewLookupService);
        var picked = await picker
            .PickAsync(candidatesResult.Value, Math.Min(CandidatesToConsider, candidatesResult.Value.Count), cancellationToken)
            .ConfigureAwait(false);
        var song = await UpsertSongAsync(picked[0], cancellationToken).ConfigureAwait(false);

        // Reserve a regeneration slot atomically before the (slow, paid) AI call, like RegenerateQuestionCommand.
        var cap = quizSettings.RegenerationCap;
        var reserved = await context.Quizzes
            .Where(q => q.Id == quiz.Id && q.RegenerationsUsed < cap)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(q => q.RegenerationsUsed, q => q.RegenerationsUsed + 1),
                cancellationToken)
            .ConfigureAwait(false);

        if (reserved == 0)
        {
            return Result.Failure<QuestionDto>(QuizErrors.RegenerationLimitReached);
        }

        Result<SingleQuestionInformation> aiResult;
        try
        {
            aiResult = await aiService
                .GenerateSingleQuestionAsync(song, section.Title, section.Description, null, null, quiz.Style)
                .ConfigureAwait(false);
        }
        catch
        {
            await ReleaseSlotAsync(quiz.Id).ConfigureAwait(false);
            throw;
        }

        if (aiResult.IsFailure)
        {
            await ReleaseSlotAsync(quiz.Id).ConfigureAwait(false);
            return Result.Failure<QuestionDto>(aiResult.ApplicationError);
        }

        context.Questions.Entry(question).CurrentValues.SetValues(new
        {
            SongId = song.Id,
            SongQuestion = aiResult.Value.Question,
            SongAnswer = aiResult.Value.Answer
        });

        QuizModeration.RequireReapprovalAfterOwnerEdit([quiz], currentUser);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        QuizModeration.InvalidateCache([quiz], cacheInvalidation);

        return new QuestionDto
        {
            Id = question.Id,
            SongId = song.Id,
            Question = aiResult.Value.Question,
            Answer = aiResult.Value.Answer,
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

    /// <summary>Tracks from the quiz's source playlists that aren't already in the quiz.</summary>
    private async Task<Result<IReadOnlyList<Track>>> GetReplacementCandidatesAsync(Quiz quiz, CancellationToken cancellationToken)
    {
        var songIdsInQuiz = quiz.Sections.SelectMany(s => s.Questions).Select(q => q.SongId).ToList();
        var identifiersInQuiz = await context.Songs
            .Where(s => songIdsInQuiz.Contains(s.Id))
            .Select(s => s.Identifier)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var used = new HashSet<string>(identifiersInQuiz, StringComparer.Ordinal);

        var candidates = new List<Track>();
        foreach (var playlistId in quiz.SourcePlaylistIds!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var tracks = await spotifyApiService.GetPlaylistTracksAsync(playlistId).ConfigureAwait(false);
            if (tracks.IsFailure)
            {
                return Result.Failure<IReadOnlyList<Track>>(tracks.ApplicationError);
            }

            candidates.AddRange(tracks.Value.Where(t => !string.IsNullOrEmpty(t.Identifier) && used.Add(t.Identifier)));
        }

        return candidates.Count == 0
            ? Result.Failure<IReadOnlyList<Track>>(QuizErrors.NoReplacementSongs)
            : Result.Success<IReadOnlyList<Track>>(candidates);
    }

    private async Task<Song> UpsertSongAsync(Track track, CancellationToken cancellationToken)
    {
        var existing = await context.Songs
            .FirstOrDefaultAsync(s => s.Identifier == track.Identifier, cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        var previewUrl = track.PreviewUrl;
        if (string.IsNullOrEmpty(previewUrl))
        {
            var lookup = await previewLookupService
                .LookupPreviewUrlAsync(track.Isrc, track.Artist, track.Title, cancellationToken)
                .ConfigureAwait(false);
            previewUrl = lookup.IsSuccess ? lookup.Value : null;
        }

        var song = new Song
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
        return song;
    }

    private Task<int> ReleaseSlotAsync(Guid quizId) =>
        context.Quizzes
            .Where(q => q.Id == quizId && q.RegenerationsUsed > 0)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(q => q.RegenerationsUsed, q => q.RegenerationsUsed - 1),
                CancellationToken.None);
}
