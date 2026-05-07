using Domain.Common;

namespace Domain.Entities;

/// <summary>
/// One row per play of a quiz. Created when a player opens the play page (solo or hosted),
/// updated when they reach the results screen. Anonymous plays leave <see cref="UserId"/>
/// null. Hosted multiplayer counts as a single session, regardless of participant count.
/// </summary>
public class QuizPlaySession : BaseEntity
{
    public required Guid QuizId { get; init; }

    public Quiz? Quiz { get; init; }

    /// <summary>Null when the player isn't logged in.</summary>
    public Guid? UserId { get; init; }

    public User? User { get; init; }

    public required QuizPlayMode Mode { get; init; }

    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>Set when the player reaches the results screen. Null while in-flight or abandoned.</summary>
    public DateTimeOffset? CompletedAt { get; set; }
}

public enum QuizPlayMode
{
    Solo = 0,
    Hosted = 1
}
