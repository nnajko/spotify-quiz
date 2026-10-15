using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Application.Common.Interfaces;

using Domain.Entities;

using Microsoft.EntityFrameworkCore;

using SharedKernel;
using SharedKernel.Errors;

namespace Application.Features.DailyChallenges;

/// <summary>
/// Loads a day's challenge, creating it on first access. The automatic song selection is
/// deterministic for a given date and catalog state, and the first stored row wins, so every
/// player gets the same five songs even if two requests race to create the day.
/// </summary>
internal static class DailyChallengeStore
{
    public static Task<DailyChallenge?> FindAsync(
        IApplicationDbContext context,
        DateOnly date,
        CancellationToken cancellationToken) =>
        // Read-only for callers (they only add result rows that reference the challenge id).
        context.DailyChallenges
            .AsNoTracking()
            .Include(c => c.Songs)
            .ThenInclude(s => s.Song)
            .FirstOrDefaultAsync(c => c.Date == date, cancellationToken);

    public static async Task<Result<DailyChallenge>> GetOrCreateAsync(
        IApplicationDbContext context,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var existing = await FindAsync(context, date, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        var songIds = await SelectSongIdsAsync(context, date, cancellationToken).ConfigureAwait(false);
        if (songIds.Count < DailyChallenge.SongCount)
        {
            return Result.Failure<DailyChallenge>(DailyChallengeErrors.NotEnoughSongs);
        }

        var challenge = Build(date, songIds, isOverridden: false);
        context.DailyChallenges.Add(challenge);

        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Another request created the same day first (unique index on Date). Use theirs.
            if (context is DbContext dbContext)
            {
                dbContext.Entry(challenge).State = EntityState.Detached;
                foreach (var song in challenge.Songs)
                {
                    dbContext.Entry(song).State = EntityState.Detached;
                }
            }

            var winner = await FindAsync(context, date, cancellationToken).ConfigureAwait(false);
            if (winner is null)
            {
                throw;
            }

            return winner;
        }

        // Reload so Song navigations are populated for the caller.
        return (await FindAsync(context, date, cancellationToken).ConfigureAwait(false))!;
    }

    public static DailyChallenge Build(DateOnly date, IReadOnlyList<Guid> songIds, bool isOverridden)
    {
        var challenge = new DailyChallenge
        {
            Date = date,
            Number = DailyChallengeCalendar.NumberFor(date),
            IsOverridden = isOverridden
        };

        for (var i = 0; i < songIds.Count; i++)
        {
            challenge.Songs.Add(new DailyChallengeSong
            {
                DailyChallengeId = challenge.Id,
                SongId = songIds[i],
                Position = i + 1
            });
        }

        return challenge;
    }

    /// <summary>
    /// Picks five songs with a preview, preferring songs not used in the last
    /// <see cref="DailyChallengeCalendar.RepeatWindowDays"/> days. The order is a hash of
    /// (date, song id), so the same date always yields the same pick for the same catalog.
    /// </summary>
    internal static async Task<IReadOnlyList<Guid>> SelectSongIdsAsync(
        IApplicationDbContext context,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var candidates = await context.Songs
            .AsNoTracking()
            .Where(s => s.PreviewUrl != null && s.PreviewUrl != "")
            .Select(s => s.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var windowStart = date.AddDays(-DailyChallengeCalendar.RepeatWindowDays);
        var recentlyUsed = await context.DailyChallengeSongs
            .AsNoTracking()
            .Where(s => s.DailyChallenge!.Date >= windowStart && s.DailyChallenge.Date < date)
            .Select(s => s.SongId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Pick(candidates, recentlyUsed.ToHashSet(), date);
    }

    internal static IReadOnlyList<Guid> Pick(IEnumerable<Guid> candidates, IReadOnlySet<Guid> recentlyUsed, DateOnly date)
    {
        var ordered = candidates
            .Distinct()
            .OrderBy(id => recentlyUsed.Contains(id)) // fresh songs first, repeats only as a fallback
            .ThenBy(id => Rank(date, id), StringComparer.Ordinal)
            .Take(DailyChallenge.SongCount)
            .ToList();

        return ordered;
    }

    private static string Rank(DateOnly date, Guid songId)
    {
        var input = Encoding.UTF8.GetBytes(
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ":" + songId.ToString("N"));
        return Convert.ToHexString(SHA256.HashData(input));
    }
}
