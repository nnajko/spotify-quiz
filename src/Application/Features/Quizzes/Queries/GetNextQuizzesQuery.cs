using System.Globalization;
using System.Text.RegularExpressions;

using Application.Abstractions.Messaging;
using Application.Common.Constants;
using Application.Common.Interfaces;

using Domain.Enums;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.Quizzes.Queries;

public sealed record NextQuizzesDto(IReadOnlyList<PublicQuizSummaryDto> Items);

/// <summary>
/// "Nästa quiz" after a solo round: up to three published quizzes like the one just played.
/// Music quizzes are matched on shared artists, decades (reliable years only) and style; trivia
/// on topic/title words, season theme and style. Everything else falls back to popularity, so
/// the list is never empty while other quizzes exist. Quizzes the signed-in caller has already
/// played are left out.
/// </summary>
/// <param name="QuizId">The quiz that was just played.</param>
/// <param name="Kind">Used only when the quiz itself can't be found (e.g. it was deleted).</param>
public sealed record GetNextQuizzesQuery(Guid QuizId, QuizKind? Kind = null) : IQuery<NextQuizzesDto>;

internal sealed partial class GetNextQuizzesQueryHandler(
    IApplicationDbContext context,
    ICacheService cacheService,
    ICurrentUser currentUser
) : IQueryHandler<GetNextQuizzesQuery, NextQuizzesDto>
{
    internal const int MaxItems = 3;

    /// <summary>How many ranked ids are cached, so already-played quizzes can be skipped per user.</summary>
    internal const int RankedCacheSize = 20;

    /// <summary>How many candidates are scored; the library is small, so this covers it.</summary>
    private const int MaxCandidates = 300;

    private const int MinRatingsToJudge = 3;
    private const double MinAverage = 3.0;

    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);

    public async Task<Result<NextQuizzesDto>> Handle(GetNextQuizzesQuery query, CancellationToken cancellationToken = default)
    {
        var cacheKey = CacheKeys.NextQuizzes(query.QuizId, query.Kind?.ToString());
        var ranked = cacheService.GetValue<List<Guid>>(cacheKey);
        if (ranked is null)
        {
            var computed = await RankAsync(query, cancellationToken).ConfigureAwait(false);
            if (computed is null)
            {
                return Result.Failure<NextQuizzesDto>(QuizErrors.NotFound);
            }

            ranked = computed;
            cacheService.SetValue(cacheKey, ranked, CacheDuration);
        }

        var ids = ranked;
        if (currentUser.UserId is { } userId && ids.Count > 0)
        {
            var played = await context.QuizScores
                .AsNoTracking()
                .Where(s => s.UserId == userId && ids.Contains(s.QuizId))
                .Select(s => s.QuizId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            // Only skip played quizzes while something unplayed is left to suggest
            var unplayed = ids.Where(id => !played.Contains(id)).ToList();
            if (unplayed.Count > 0)
            {
                ids = unplayed;
            }
        }

        var chosen = ids.Take(MaxItems).ToList();
        var summaries = await context.Quizzes
            .AsNoTracking()
            .Where(q => chosen.Contains(q.Id) && q.PublicationStatus == PublicationStatus.Approved && !q.IsPartyOnly)
            .Select(PublicQuizSummaryProjection.ToSummary)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var ordered = chosen
            .Select(id => summaries.Find(s => s.Id == id))
            .OfType<PublicQuizSummaryDto>()
            .ToList();
        return new NextQuizzesDto(ordered);
    }

    /// <summary>Returns ranked candidate ids, or null when neither the quiz nor a kind is known.</summary>
    private async Task<List<Guid>?> RankAsync(GetNextQuizzesQuery query, CancellationToken cancellationToken)
    {
        var source = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.Id == query.QuizId)
            .Select(q => new QuizFacts(q.Id, q.Kind, q.Style, q.Theme, q.Topic, q.Title, q.RatingCount, q.RatingAverage, q.Favorites.Count))
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var kind = source?.Kind ?? query.Kind;
        if (kind is null)
        {
            return null;
        }

        var candidates = await context.Quizzes
            .AsNoTracking()
            .Where(q => q.PublicationStatus == PublicationStatus.Approved && !q.IsPartyOnly && q.Kind == kind && q.Id != query.QuizId)
            .Where(q => q.RatingCount < MinRatingsToJudge || q.RatingAverage == null || q.RatingAverage >= MinAverage)
            .OrderByDescending(q => q.RatingCount)
            .ThenByDescending(q => q.Created)
            .Take(MaxCandidates)
            .Select(q => new QuizFacts(q.Id, q.Kind, q.Style, q.Theme, q.Topic, q.Title, q.RatingCount, q.RatingAverage, q.Favorites.Count))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (candidates.Count == 0)
        {
            return [];
        }

        var songsByQuiz = kind == QuizKind.Music && source is not null
            ? await LoadSongFactsAsync([source.Id, .. candidates.Select(c => c.Id)], cancellationToken).ConfigureAwait(false)
            : [];

        var sourceProfile = source is null ? null : Profile.For(source, songsByQuiz);

        return candidates
            .Select(c => (c.Id, Score: sourceProfile is null ? 0 : Similarity(sourceProfile, Profile.For(c, songsByQuiz)), Popularity: Popularity(c)))
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Popularity)
            .Take(RankedCacheSize)
            .Select(x => x.Id)
            .ToList();
    }

    private async Task<Dictionary<Guid, List<SongFacts>>> LoadSongFactsAsync(List<Guid> quizIds, CancellationToken cancellationToken)
    {
        var pairs = await context.Quizzes
            .AsNoTracking()
            .Where(q => quizIds.Contains(q.Id))
            .SelectMany(q => q.Sections.SelectMany(s => s.Questions).Select(question => new { QuizId = q.Id, question.SongId }))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var songIds = pairs.Select(p => p.SongId).Distinct().ToList();
        var songs = await context.Songs
            .AsNoTracking()
            .Where(s => songIds.Contains(s.Id))
            .Select(s => new { s.Id, s.Artist, s.Year, s.IsYearReliable })
            .ToDictionaryAsync(s => s.Id, cancellationToken)
            .ConfigureAwait(false);

        return pairs
            .Where(p => songs.ContainsKey(p.SongId))
            .GroupBy(p => p.QuizId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(p => songs[p.SongId]).Select(s => new SongFacts(s.Artist, s.IsYearReliable ? s.Year : null)).ToList());
    }

    /// <summary>Higher is more similar. Shared artists weigh most, then decades, theme and words, then style.</summary>
    internal static double Similarity(Profile source, Profile candidate)
    {
        var score = 0.0;
        score += Math.Min(3, source.Artists.Intersect(candidate.Artists).Count()) * 3;
        score += source.Decades.Intersect(candidate.Decades).Count() * 2;
        score += Math.Min(3, source.Words.Intersect(candidate.Words).Count()) * 3;
        if (source.Theme is not null && source.Theme == candidate.Theme)
        {
            score += 2;
        }

        if (source.Style == candidate.Style)
        {
            score += 1;
        }

        return score;
    }

    private static double Popularity(QuizFacts quiz) =>
        (quiz.RatingCount >= MinRatingsToJudge ? (quiz.RatingAverage ?? 0) : 3.0) + Math.Log10(1 + quiz.RatingCount + quiz.FavoriteCount);

    internal sealed record QuizFacts(
        Guid Id,
        QuizKind Kind,
        QuizStyle Style,
        string? Theme,
        string? Topic,
        string Title,
        int RatingCount,
        double? RatingAverage,
        int FavoriteCount);

    internal sealed record SongFacts(string Artist, int? Year);

    internal sealed record Profile(QuizStyle Style, string? Theme, HashSet<string> Artists, HashSet<int> Decades, HashSet<string> Words)
    {
        /// <summary>A decade counts when at least this many songs with a reliable year are from it.</summary>
        private const int MinSongsPerDecade = 2;

        public static Profile For(QuizFacts quiz, Dictionary<Guid, List<SongFacts>> songsByQuiz)
        {
            var songs = songsByQuiz.GetValueOrDefault(quiz.Id) ?? [];
            var artists = songs
                .Select(s => s.Artist.Trim().ToUpperInvariant())
                .Where(a => a.Length > 0)
                .ToHashSet(StringComparer.Ordinal);
            var decades = songs
                .Where(s => s.Year is > 1900)
                .GroupBy(s => s.Year!.Value / 10 * 10)
                .Where(g => g.Count() >= MinSongsPerDecade)
                .Select(g => g.Key)
                .ToHashSet();
            var words = quiz.Kind == QuizKind.Trivia ? Keywords($"{quiz.Topic} {quiz.Title}") : [];
            return new Profile(quiz.Style, quiz.Theme, artists, decades, words);
        }
    }

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "och", "eller", "för", "med", "som", "från", "till", "över", "under", "inte", "alla", "allt", "mitt", "ditt",
        "quiz", "quizet", "frågesport", "frågor", "fråga", "kluriga", "svåra", "lätta", "stora", "bästa",
        "the", "and", "for", "with", "from", "about", "trivia", "questions"
    };

    /// <summary>Lower-case words of at least four letters that aren't filler, for matching trivia topics.</summary>
    internal static HashSet<string> Keywords(string text) =>
        WordPattern().Matches(text.ToLower(CultureInfo.GetCultureInfo("sv-SE")))
            .Select(m => m.Value)
            .Where(w => w.Length >= 4 && !StopWords.Contains(w))
            .ToHashSet(StringComparer.Ordinal);

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex WordPattern();
}
