using System.Collections.ObjectModel;

using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// One Wordle-style daily song challenge. Exactly one row per calendar day (Europe/Stockholm).
/// Created lazily the first time anyone opens that day's challenge, or ahead of time by an admin
/// override. Once created, the songs never change for players, so everyone gets the same puzzle.
/// </summary>
public class DailyChallenge : BaseEntity
{
    /// <summary>Number of songs in every daily challenge.</summary>
    public const int SongCount = 5;

    /// <summary>The Stockholm calendar date this challenge belongs to. Unique.</summary>
    public required DateOnly Date { get; init; }

    /// <summary>Sequential challenge number shown to players ("Quizlas #142").</summary>
    public required int Number { get; init; }

    /// <summary>True when an admin picked the songs instead of the automatic selection.</summary>
    public bool IsOverridden { get; set; }

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public Collection<DailyChallengeSong> Songs { get; init; } = [];
}
