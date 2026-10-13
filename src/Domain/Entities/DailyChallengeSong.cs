using Domain.Common;

namespace Domain.Entities;

/// <summary>A song at a given position (1-based) in a <see cref="DailyChallenge"/>.</summary>
public class DailyChallengeSong : BaseEntity
{
    public required Guid DailyChallengeId { get; init; }

    public DailyChallenge? DailyChallenge { get; init; }

    public required Guid SongId { get; init; }

    public Song? Song { get; init; }

    /// <summary>1-based position within the challenge.</summary>
    public required int Position { get; init; }
}
