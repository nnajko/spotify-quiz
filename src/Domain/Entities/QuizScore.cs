using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// A logged-in user's best solo score on an approved quiz, for the per-quiz leaderboard.
/// One row per (quiz, user). Scores are computed server-side from the submitted answers.
/// </summary>
public class QuizScore : BaseEntity
{
    public required Guid QuizId { get; init; }

    public Quiz? Quiz { get; init; }

    public required Guid UserId { get; init; }

    public User? User { get; init; }

    /// <summary>Best points achieved (1 per correct answer + 1 per correct artist).</summary>
    public int Points { get; set; }

    /// <summary>Maximum points possible when <see cref="Points"/> was achieved.</summary>
    public int MaxPoints { get; set; }

    /// <summary>When the current best score was achieved. Earlier wins ties.</summary>
    public DateTimeOffset AchievedAt { get; set; }

    /// <summary>Number of scored solo plays by this user on this quiz.</summary>
    public int Plays { get; set; }
}
