using Application.Abstractions.Interfaces;
using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Common.MultipleChoice;
using Application.Features.LiveGames;
using Application.Features.Quizzes;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Party.Commands;

/// <summary>
/// Starts a party from a public playlist: no AI and no credit (see <see cref="PartyQuiz"/>).
/// Starting the same playlist again within a day reuses that party. Parties from the whole song
/// library are <see cref="CreateLibraryPartyCommand"/>.
/// </summary>
public sealed record CreatePartyFromPlaylistCommand : ICommand<CreatedPartyDto>
{
    public required string PlaylistUrl { get; init; }
}

internal sealed class CreatePartyFromPlaylistCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    ISpotifyApiService spotifyApiService,
    IPreviewLookupService previewLookupService,
    IRateLimitService rateLimitService,
    TimeProvider timeProvider
) : ICommandHandler<CreatePartyFromPlaylistCommand, CreatedPartyDto>
{
    /// <summary>Songs per party: about ten minutes of play.</summary>
    internal const int MaxSongs = 20;

    private static readonly TimeSpan ReuseWindow = TimeSpan.FromDays(1);

    public async Task<Result<CreatedPartyDto>> Handle(CreatePartyFromPlaylistCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<CreatedPartyDto>(UserErrors.Unauthorized);
        }

        var playlistId = SpotifySongImport.ParsePlaylistId(command.PlaylistUrl);
        if (playlistId is null)
        {
            return Result.Failure<CreatedPartyDto>(SpotifyErrors.InvalidPlaylistUrl);
        }

        // Same playlist again (e.g. "Kör igen" or a second device): reuse the recent party.
        var since = timeProvider.GetUtcNow() - ReuseWindow;
        var recent = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.OwnerId == userId && q.IsPartyOnly && q.SourcePlaylistIds == playlistId && q.Created >= since)
            .OrderByDescending(q => q.Created)
            .Select(q => new { q.Id, SongCount = q.Sections.SelectMany(s => s.Questions).Count() })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (recent is not null)
        {
            return new CreatedPartyDto { QuizId = recent.Id, SongCount = recent.SongCount, Reused = true };
        }

        // Free, but each party costs Spotify and preview lookups, so keep a per-user ceiling.
        if (!currentUser.IsAdmin && !rateLimitService.TryAcquire(PartyQuiz.RateLimitKey, userId.ToString(), PartyQuiz.MaxPartiesPerWindow, PartyQuiz.RateLimitWindowMinutes))
        {
            return Result.Failure<CreatedPartyDto>(PartyErrors.RateLimited);
        }

        var tracksResult = await spotifyApiService.GetPlaylistTracksAsync(playlistId).ConfigureAwait(false);
        if (tracksResult.IsFailure)
        {
            return Result.Failure<CreatedPartyDto>(tracksResult.ApplicationError);
        }

        var tracks = tracksResult.Value
            .Where(t => !string.IsNullOrEmpty(t.Identifier))
            .DistinctBy(t => t.Identifier, StringComparer.Ordinal)
            .ToArray();
        if (tracks.Length < PartyQuestionBuilder.MinSongs)
        {
            return Result.Failure<CreatedPartyDto>(PartyErrors.NotEnoughSongs);
        }

        var picked = await new PreviewAwareTrackPicker(context, previewLookupService)
            .PickAsync(tracks, MaxSongs, cancellationToken)
            .ConfigureAwait(false);

        var songsResult = await SpotifySongImport
            .UpsertSongsAsync(context, spotifyApiService, previewLookupService, [.. picked.Select(t => t.Identifier)], cancellationToken)
            .ConfigureAwait(false);
        if (songsResult.IsFailure)
        {
            return Result.Failure<CreatedPartyDto>(songsResult.ApplicationError);
        }

        // Keep the picked order; party mode needs every song to have a clip.
        var byIdentifier = songsResult.Value.ToDictionary(s => s.Identifier, StringComparer.Ordinal);
        var songs = picked
            .Select(t => byIdentifier.GetValueOrDefault(t.Identifier))
            .Where(s => s is not null && !string.IsNullOrEmpty(s.PreviewUrl))
            .Select(s => s!)
            .Take(MaxSongs)
            .ToList();

        var playable = PartyQuestionBuilder.Build([.. songs.Select(s => new PartySong(s.Id, s.Title, s.Artist, s.IsYearReliable ? s.Year : null, s.Isrc))]);
        if (songs.Count < PartyQuestionBuilder.MinSongs || playable.Count < LiveGameQuestionFactory.MinPartyQuestions)
        {
            return Result.Failure<CreatedPartyDto>(PartyErrors.NotEnoughSongs);
        }

        var nameResult = await spotifyApiService.GetPlaylistNameAsync(playlistId).ConfigureAwait(false);
        var title = nameResult.IsSuccess && !string.IsNullOrWhiteSpace(nameResult.Value) ? nameResult.Value.Trim() : "Party";

        var quiz = PartyQuiz.Create(userId, title, songs, playlistId, timeProvider.GetUtcNow());
        context.Quizzes.Add(quiz);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new CreatedPartyDto { QuizId = quiz.Id, SongCount = songs.Count, Reused = false };
    }
}
