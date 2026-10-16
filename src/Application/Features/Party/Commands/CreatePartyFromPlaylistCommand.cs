using System.Collections.ObjectModel;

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
/// Starts a party straight from a public playlist: no AI and no credit. The songs are stored as a
/// lightweight, private "party-only" quiz owned by the user, so the existing host flow, replays and
/// share links work unchanged. Starting the same playlist again within a day reuses that quiz.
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

    private const string RateLimitKey = "party-create";
    private const int MaxPartiesPerWindow = 10;
    private const int RateLimitWindowMinutes = 60;
    private static readonly TimeSpan ReuseWindow = TimeSpan.FromDays(1);
    private const int MaxTitleLength = 100;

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
        if (!currentUser.IsAdmin && !rateLimitService.TryAcquire(RateLimitKey, userId.ToString(), MaxPartiesPerWindow, RateLimitWindowMinutes))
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

        var playable = PartyQuestionBuilder.Build([.. songs.Select(s => new PartySong(s.Id, s.Title, s.Artist))]);
        if (songs.Count < PartyQuestionBuilder.MinSongs || playable.Count < LiveGameQuestionFactory.MinPartyQuestions)
        {
            return Result.Failure<CreatedPartyDto>(PartyErrors.NotEnoughSongs);
        }

        var nameResult = await spotifyApiService.GetPlaylistNameAsync(playlistId).ConfigureAwait(false);
        var title = nameResult.IsSuccess && !string.IsNullOrWhiteSpace(nameResult.Value) ? nameResult.Value.Trim() : "Party";
        if (title.Length > MaxTitleLength)
        {
            title = title[..MaxTitleLength];
        }

        var quiz = new Quiz
        {
            Title = title,
            Description = string.Empty,
            DecisiveQuestion = string.Empty,
            DecisiveAnswer = string.Empty,
            OwnerId = userId,
            Kind = QuizKind.Music,
            IsPartyOnly = true,
            SourcePlaylistIds = playlistId,
            Sections = BuildSections(songs),
            // Set here too (the auditing interceptor also does) so the reuse window is exact.
            Created = timeProvider.GetUtcNow()
        };

        context.Quizzes.Add(quiz);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new CreatedPartyDto { QuizId = quiz.Id, SongCount = songs.Count, Reused = false };
    }

    /// <summary>
    /// Two rounds when there are enough songs, so the double-points final has something to
    /// double: the last third is the final. Questions only hold the song; party mode needs no
    /// written question or answer.
    /// </summary>
    internal static Collection<Section> BuildSections(IReadOnlyList<Song> songs)
    {
        var finalCount = songs.Count >= 10 ? songs.Count / 3 : 0;
        var warmUp = songs.Take(songs.Count - finalCount).ToList();
        var final = songs.Skip(songs.Count - finalCount).ToList();

        var sections = new Collection<Section> { CreateSection(finalCount > 0 ? "Uppvärmning" : "Party", 0, warmUp) };
        if (final.Count > 0)
        {
            sections.Add(CreateSection("Final", 1, final));
        }

        return sections;
    }

    private static Section CreateSection(string title, int order, IReadOnlyList<Song> songs) => new()
    {
        Title = title,
        Description = string.Empty,
        Order = order,
        Questions = new Collection<Question>([.. songs.Select((song, index) => new Question
        {
            SongId = song.Id,
            SongQuestion = string.Empty,
            SongAnswer = string.Empty,
            Order = index
        })])
    };
}
