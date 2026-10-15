namespace Application.Common.DTOs;

/// <summary>Result of submitting a solo play's answers for server-side scoring.</summary>
public sealed record QuizScoreResultDto
{
    public required int Points { get; init; }
    public required int MaxPoints { get; init; }
    public required int CorrectAnswers { get; init; }
    public required int CorrectArtists { get; init; }

    /// <summary>"Gissa året" points (not part of <see cref="Points"/> or the leaderboard).</summary>
    public int YearPoints { get; init; }
    public int MaxYearPoints { get; init; }

    /// <summary>True when this play beat (or set) the user's stored best score.</summary>
    public required bool IsPersonalBest { get; init; }

    /// <summary>True when the player is logged in and therefore listed on the leaderboard.</summary>
    public required bool Listed { get; init; }

    /// <summary>Rank this score has (or would have, for anonymous players) on the leaderboard.</summary>
    public required int Rank { get; init; }
}

public sealed record QuizLeaderboardDto
{
    public required IReadOnlyList<QuizLeaderboardEntryDto> Entries { get; init; }

    /// <summary>The current user's own entry, also when outside the top list. Null if none.</summary>
    public required QuizLeaderboardEntryDto? Me { get; init; }

    public required int TotalPlayers { get; init; }
}

public sealed record QuizLeaderboardEntryDto
{
    public required int Rank { get; init; }
    public required string DisplayName { get; init; }
    public required int Points { get; init; }
    public required int MaxPoints { get; init; }
    public required DateTimeOffset AchievedAt { get; init; }
    public required bool IsCurrentUser { get; init; }
}
