using Application.Abstractions.Messaging;
using Application.Common.Interfaces;
using Application.Common.MultipleChoice;
using Application.Common.Previews;
using Application.Common.Scoring;
using Application.Features.LiveGames;

using Domain.Entities;
using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Party.Commands;

/// <summary>
/// Starts a party from the whole song library: random songs with a preview clip, optionally from
/// one decade. No AI and no credit; every start is a fresh pick (see <see cref="PartyQuiz"/>).
/// </summary>
public sealed record CreateLibraryPartyCommand : ICommand<CreatedPartyDto>
{
    /// <summary>First year of a decade (e.g. 1980 for the 80s), or null for all songs.</summary>
    public int? Decade { get; init; }

    /// <summary>10, 15 or 25 songs. Null means medium.</summary>
    public QuizLength? Length { get; init; }
}

internal sealed class CreateLibraryPartyCommandHandler(
    IApplicationDbContext context,
    ICurrentUser currentUser,
    IRateLimitService rateLimitService,
    TimeProvider timeProvider
) : ICommandHandler<CreateLibraryPartyCommand, CreatedPartyDto>
{
    /// <summary>Random candidates fetched per wanted song, so artists can be spread out.</summary>
    private const int CandidateFactor = 4;

    /// <summary>Oldest decade a party can be filtered on.</summary>
    internal const int FirstDecade = 1900;

    public async Task<Result<CreatedPartyDto>> Handle(CreateLibraryPartyCommand command, CancellationToken cancellationToken = default)
    {
        if (!currentUser.IsAuthenticated || currentUser.UserId is not { } userId)
        {
            return Result.Failure<CreatedPartyDto>(UserErrors.Unauthorized);
        }

        if (command.Decade is { } requested && !IsValidDecade(requested, timeProvider.GetUtcNow().Year))
        {
            return Result.Failure<CreatedPartyDto>(PartyErrors.InvalidDecade);
        }

        if (!currentUser.IsAdmin && !rateLimitService.TryAcquire(PartyQuiz.RateLimitKey, userId.ToString(), PartyQuiz.MaxPartiesPerWindow, PartyQuiz.RateLimitWindowMinutes))
        {
            return Result.Failure<CreatedPartyDto>(PartyErrors.RateLimited);
        }

        var target = SongCount(command.Length);

        // Sample in the database (ORDER BY random) instead of loading the library, then spread the
        // artists in memory. A decade only uses songs whose original release year is trusted.
        var songs = context.Songs.AsNoTracking().Where(s => s.PreviewUrl != null && s.PreviewUrl != string.Empty);
        if (command.Decade is { } decade)
        {
            songs = songs.Where(s => s.IsYearReliable && s.Year >= decade && s.Year <= decade + 9);
        }

        var candidates = await songs
            .OrderBy(_ => Guid.NewGuid())
            .Take(target * CandidateFactor)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var picked = PickSpread(candidates, target);
        var playable = PartyQuestionBuilder.Build([.. picked.Select(s => new PartySong(s.Id, s.Title, s.Artist, s.IsYearReliable ? s.Year : null, s.Isrc))]);
        if (picked.Count < PartyQuestionBuilder.MinSongs || playable.Count < LiveGameQuestionFactory.MinPartyQuestions)
        {
            return Result.Failure<CreatedPartyDto>(PartyErrors.NotEnoughLibrarySongs);
        }

        var quiz = PartyQuiz.Create(userId, Title(command.Decade), picked, sourcePlaylistId: null, timeProvider.GetUtcNow());
        context.Quizzes.Add(quiz);
        await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new CreatedPartyDto { QuizId = quiz.Id, SongCount = picked.Count, Reused = false };
    }

    internal static bool IsValidDecade(int decade, int currentYear) =>
        decade % 10 == 0 && decade >= FirstDecade && decade <= currentYear;

    internal static int SongCount(QuizLength? length) => length switch
    {
        QuizLength.Short => QuizSongLimits.ShortLength,
        QuizLength.Long => QuizSongLimits.LongLength,
        _ => QuizSongLimits.MediumLength
    };

    /// <summary>"Party – 80-tal" for a decade, "Party – blandat" for all songs.</summary>
    internal static string Title(int? decade) =>
        decade is { } d ? $"Party – {d % 100:00}-tal" : "Party – blandat";

    /// <summary>
    /// Picks up to <paramref name="count"/> songs in candidate order: first one song per artist,
    /// then (if the pool is thin) more songs by artists already picked. Songs whose title is the
    /// same or nearly the same as one already picked are always skipped, so the options stay
    /// clearly different.
    /// </summary>
    internal static List<Song> PickSpread(IReadOnlyList<Song> candidates, int count)
    {
        var picked = new List<Song>(count);
        var titles = new List<string>(count);
        var artists = new HashSet<string>(StringComparer.Ordinal);

        foreach (var spreadArtists in new[] { true, false })
        {
            foreach (var song in candidates)
            {
                if (picked.Count == count)
                {
                    return picked;
                }

                if (picked.Contains(song))
                {
                    continue;
                }

                var title = PreviewSearchText.CleanTitle(song.Title);
                var artist = FuzzyMatcher.NormalizeName(PreviewSearchText.PrimaryArtist(song.Artist));
                if (string.IsNullOrWhiteSpace(title)
                    || (spreadArtists && artists.Contains(artist))
                    || titles.Any(t => PartyQuestionBuilder.IsSameOrNearlySame(t, title)))
                {
                    continue;
                }

                picked.Add(song);
                titles.Add(title);
                artists.Add(artist);
            }
        }

        return picked;
    }
}
