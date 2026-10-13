using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// A player's progress on one daily challenge. Logged-in players are identified by
/// <see cref="UserId"/>, anonymous players by a random <see cref="PlayerKey"/> kept in their
/// browser. Each position can be answered once; the first guess is final.
/// </summary>
public class DailyChallengeResult : BaseEntity
{
    /// <summary>Not answered yet.</summary>
    public const char Unanswered = '_';

    /// <summary>Artist and title both correct.</summary>
    public const char BothCorrect = 'B';

    /// <summary>Only the artist correct.</summary>
    public const char ArtistOnly = 'A';

    /// <summary>Only the title correct.</summary>
    public const char TitleOnly = 'T';

    /// <summary>Neither correct (or skipped).</summary>
    public const char NoneCorrect = 'N';

    public required Guid DailyChallengeId { get; init; }

    public DailyChallenge? DailyChallenge { get; init; }

    /// <summary>Denormalized challenge date, used for streak calculations.</summary>
    public required DateOnly ChallengeDate { get; init; }

    /// <summary>Set for logged-in players.</summary>
    public Guid? UserId { get; init; }

    public User? User { get; init; }

    /// <summary>Set for anonymous players: a random id stored in the browser.</summary>
    public string? PlayerKey { get; init; }

    /// <summary>One mark per position, see the constants on this class.</summary>
    public string Marks { get; set; } = new(Unanswered, DailyChallenge.SongCount);

    public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Set when every position has been answered.</summary>
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>Number of songs where both artist and title were correct.</summary>
    public int Score => Marks.Count(m => m == BothCorrect);
}
