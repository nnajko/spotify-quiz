namespace Application.Common.DTOs;

/// <summary>Today's challenge as seen by a player. Song details stay hidden until answered.</summary>
public sealed record DailyChallengeDto
{
    public required int Number { get; init; }
    public required DateOnly Date { get; init; }

    /// <summary>When the next challenge becomes available (UTC).</summary>
    public required DateTimeOffset NextChallengeAt { get; init; }

    public required IReadOnlyList<DailyChallengeSongDto> Songs { get; init; }
    public required DailyProgressDto Progress { get; init; }
}

/// <summary>A song slot before it is answered: only the audio preview, nothing that reveals it.</summary>
public sealed record DailyChallengeSongDto
{
    public required int Position { get; init; }
    public required string? PreviewUrl { get; init; }
}

public sealed record DailyProgressDto
{
    /// <summary>One character per song: B (both correct), A (artist only), T (title only), N (none), _ (unanswered).</summary>
    public required string Marks { get; init; }
    public required bool Completed { get; init; }

    /// <summary>Songs with both artist and title correct.</summary>
    public required int Score { get; init; }

    /// <summary>Full song details for the positions already answered.</summary>
    public required IReadOnlyList<DailySongRevealDto> Reveals { get; init; }
}

public sealed record DailySongRevealDto
{
    public required int Position { get; init; }
    public required string Mark { get; init; }
    public required bool ArtistCorrect { get; init; }
    public required bool TitleCorrect { get; init; }
    public required string Artist { get; init; }
    public required string Title { get; init; }
    public required string Album { get; init; }
    public required int Year { get; init; }

    /// <summary>Spotify track id, for an "Open in Spotify" link after the reveal.</summary>
    public required string SpotifyTrackId { get; init; }
}

public sealed record DailyGuessResultDto
{
    public required DailySongRevealDto Reveal { get; init; }
    public required DailyProgressDto Progress { get; init; }
}

/// <summary>Server-stored statistics for a logged-in player.</summary>
public sealed record DailyStatsDto
{
    public required int Played { get; init; }
    public required int CurrentStreak { get; init; }
    public required int MaxStreak { get; init; }

    /// <summary>Index = score (0-5), value = number of completed challenges with that score.</summary>
    public required IReadOnlyList<int> Distribution { get; init; }

    /// <summary>Number of the most recently completed challenge, if any.</summary>
    public required int? LastPlayedNumber { get; init; }
}

public sealed record AdminDailyChallengeDayDto
{
    public required DateOnly Date { get; init; }
    public required int Number { get; init; }

    /// <summary>False for future days that will be picked automatically when first opened.</summary>
    public required bool Exists { get; init; }
    public required bool IsOverridden { get; init; }
    public required int PlayerCount { get; init; }

    /// <summary>Whether an admin may still change this day's songs.</summary>
    public required bool CanEdit { get; init; }
    public required IReadOnlyList<AdminDailyChallengeSongDto> Songs { get; init; }
}

public sealed record AdminDailyChallengeSongDto
{
    public required int Position { get; init; }
    public required Guid SongId { get; init; }
    public required string Artist { get; init; }
    public required string Title { get; init; }
}
